using System.Buffers.Binary;

namespace ChristmasBox.Services;

internal sealed record ReactionGalleryEntry(string Uri, bool IsPending);

internal interface IReactionGalleryStore
{
    ReactionGalleryEntry? Find(string name);
    ReactionGalleryEntry CreatePending(string name);
    Stream OpenWrite(ReactionGalleryEntry entry);
    Stream OpenRead(ReactionGalleryEntry entry);
    void Publish(ReactionGalleryEntry entry);
    void ValidateVideo(string path);
}

internal sealed class ReactionGalleryPublisher(IReactionGalleryStore store)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<string> PublishAsync(Guid sessionId, string path)
    {
        if (sessionId == Guid.Empty)
        {
            throw new ArgumentException("Een opnamesessie is vereist.", nameof(sessionId));
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var name = $"reaction-{sessionId:N}.mp4";
        await _gate.WaitAsync();
        try
        {
            var entry = store.Find(name);
            if (entry is { IsPending: false } && !File.Exists(path))
            {
                return entry.Uri;
            }

            ValidateContainer(path);
            store.ValidateVideo(path);

            if (entry is { IsPending: false })
            {
                await VerifyCopyAsync(path, entry);
            }
            else
            {
                entry ??= store.CreatePending(name);
                var created = store.Find(name);
                if (created is null || !created.IsPending || created.Uri != entry.Uri)
                {
                    throw new IOException("De tijdelijke galerij-opname kon niet uniek worden gevonden.");
                }

                await using (var source = File.OpenRead(path))
                await using (var target = store.OpenWrite(entry))
                {
                    await source.CopyToAsync(target);
                    await target.FlushAsync();
                }
                await VerifyCopyAsync(path, entry);
                store.Publish(entry);
                var published = store.Find(name);
                if (published is null || published.IsPending || published.Uri != entry.Uri)
                {
                    throw new IOException("De galerij-publicatie kon niet worden bevestigd.");
                }
            }

            File.Delete(path);
            return entry.Uri;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task VerifyCopyAsync(string path, ReactionGalleryEntry entry)
    {
        await using var source = File.OpenRead(path);
        await using var target = store.OpenRead(entry);
        var sourceBuffer = new byte[81920];
        var targetBuffer = new byte[sourceBuffer.Length];
        int count;
        while ((count = await source.ReadAsync(sourceBuffer)) != 0)
        {
            await target.ReadExactlyAsync(targetBuffer.AsMemory(0, count));
            if (!sourceBuffer.AsSpan(0, count).SequenceEqual(targetBuffer.AsSpan(0, count)))
            {
                throw new IOException("De galerij-opname komt niet overeen met het origineel.");
            }
        }
        if (await target.ReadAsync(targetBuffer.AsMemory(0, 1)) != 0)
        {
            throw new IOException("De galerij-opname is groter dan het origineel.");
        }
    }

    private static void ValidateContainer(string path)
    {
        using var source = File.OpenRead(path);
        Span<byte> header = stackalloc byte[16];
        var hasType = false;
        var hasMovie = false;
        var hasMedia = false;
        while (source.Position < source.Length)
        {
            var remaining = source.Length - source.Position;
            if (remaining < 8)
            {
                throw new InvalidDataException("De MP4 bevat een onvolledige box-header.");
            }
            source.ReadExactly(header[..8]);
            var size = (ulong)BinaryPrimitives.ReadUInt32BigEndian(header[..4]);
            var headerSize = 8;
            if (size == 1)
            {
                if (remaining < 16)
                {
                    throw new InvalidDataException("De MP4 bevat een onvolledige box-header.");
                }
                source.ReadExactly(header[8..16]);
                size = BinaryPrimitives.ReadUInt64BigEndian(header[8..16]);
                headerSize = 16;
            }
            if (size < (ulong)headerSize || size > (ulong)remaining)
            {
                throw new InvalidDataException("De MP4 bevat een onvolledige box.");
            }

            var type = header.Slice(4, 4);
            hasType |= type.SequenceEqual("ftyp"u8);
            hasMovie |= type.SequenceEqual("moov"u8) && size > (ulong)headerSize;
            hasMedia |= type.SequenceEqual("mdat"u8) && size > (ulong)headerSize;
            source.Seek((long)size - headerSize, SeekOrigin.Current);
        }
        if (!hasType || !hasMovie || !hasMedia)
        {
            throw new InvalidDataException("De MP4 is niet volledig gefinaliseerd.");
        }
    }
}
