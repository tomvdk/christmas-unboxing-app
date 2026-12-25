using System.Buffers.Binary;
using ChristmasBox.Services;

namespace ChristmasBox.Tests;

public sealed class ReactionGalleryPublisherTests
{
    [Fact]
    public async Task PublishesVerifiedCopyAndRemovesPrivateFile()
    {
        using var fixture = new Fixture();
        var id = Guid.NewGuid();
        var path = fixture.CreateRecording(id);

        var uri = await fixture.Publisher.PublishAsync(id, path);

        var entry = Assert.Single(fixture.Store.Entries);
        Assert.Equal($"reaction-{id:N}.mp4", entry.Key);
        Assert.Equal(uri, entry.Value.Uri);
        Assert.False(entry.Value.IsPending);
        Assert.Equal(fixture.Content, entry.Value.Bytes);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task IncompleteMp4IsNotPublishedAndRemainsPrivate()
    {
        using var fixture = new Fixture();
        var id = Guid.NewGuid();
        var path = fixture.CreateRecording(id, fixture.Content[..^1]);

        await Assert.ThrowsAsync<InvalidDataException>(() => fixture.Publisher.PublishAsync(id, path));

        Assert.True(File.Exists(path));
        Assert.Empty(fixture.Store.Entries);
    }

    [Fact]
    public async Task FailedCopyPreservesPrivateFileAndRetryReusesPendingEntry()
    {
        using var fixture = new Fixture();
        var id = Guid.NewGuid();
        var path = fixture.CreateRecording(id);
        fixture.Store.CorruptRead = true;

        await Assert.ThrowsAnyAsync<IOException>(() => fixture.Publisher.PublishAsync(id, path));
        Assert.True(File.Exists(path));
        Assert.True(Assert.Single(fixture.Store.Entries).Value.IsPending);

        fixture.Store.CorruptRead = false;
        await fixture.Publisher.PublishAsync(id, path);
        Assert.False(File.Exists(path));
        Assert.False(Assert.Single(fixture.Store.Entries).Value.IsPending);
        Assert.Equal(1, fixture.Store.Created);
    }

    [Fact]
    public async Task RetryingAfterUnconfirmedPublicationDoesNotCreateDuplicate()
    {
        using var fixture = new Fixture();
        var id = Guid.NewGuid();
        var path = fixture.CreateRecording(id);
        fixture.Store.FailVerificationOnce = true;

        await Assert.ThrowsAsync<IOException>(() => fixture.Publisher.PublishAsync(id, path));
        Assert.True(File.Exists(path));
        Assert.False(Assert.Single(fixture.Store.Entries).Value.IsPending);

        var afterRestart = new ReactionGalleryPublisher(fixture.Store);
        await afterRestart.PublishAsync(id, path);
        await afterRestart.PublishAsync(id, path);
        Assert.False(File.Exists(path));
        Assert.Equal(1, fixture.Store.Created);
    }

    [Fact]
    public async Task ConcurrentDuplicateAttemptsPublishOnlyOneEntry()
    {
        using var fixture = new Fixture();
        var id = Guid.NewGuid();
        var path = fixture.CreateRecording(id);

        var results = await Task.WhenAll(
            fixture.Publisher.PublishAsync(id, path),
            fixture.Publisher.PublishAsync(id, path));

        Assert.Equal(results[0], results[1]);
        Assert.Equal(1, fixture.Store.Created);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task ExistingPublishedRecordingIsNeverOverwrittenByDifferentContent()
    {
        using var fixture = new Fixture();
        var id = Guid.NewGuid();
        var path = fixture.CreateRecording(id);
        await fixture.Publisher.PublishAsync(id, path);

        var different = (byte[])fixture.Content.Clone();
        different[10] ^= 1;
        fixture.CreateRecording(id, different);
        await Assert.ThrowsAsync<IOException>(() => fixture.Publisher.PublishAsync(id, path));

        Assert.True(File.Exists(path));
        Assert.Equal(fixture.Content, Assert.Single(fixture.Store.Entries).Value.Bytes);
        Assert.Equal(1, fixture.Store.Created);
    }

    [Fact]
    public async Task ConsecutiveRecordingsHaveDistinctGalleryEntries()
    {
        using var fixture = new Fixture();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var firstPath = fixture.CreateRecording(first);
        var secondPath = fixture.CreateRecording(second);

        var results = await Task.WhenAll(
            fixture.Publisher.PublishAsync(first, firstPath),
            fixture.Publisher.PublishAsync(second, secondPath));

        Assert.NotEqual(results[0], results[1]);
        Assert.Equal(2, fixture.Store.Entries.Count);
        Assert.False(File.Exists(firstPath));
        Assert.False(File.Exists(secondPath));
    }

    [Fact]
    public async Task InvalidVideoAndUnsupportedStoragePreservePrivateFile()
    {
        using var fixture = new Fixture();
        var id = Guid.NewGuid();
        var path = fixture.CreateRecording(id);
        fixture.Store.ValidationError = new InvalidDataException("Invalid video");
        await Assert.ThrowsAsync<InvalidDataException>(() => fixture.Publisher.PublishAsync(id, path));
        Assert.True(File.Exists(path));
        Assert.Empty(fixture.Store.Entries);

        fixture.Store.ValidationError = null;
        fixture.Store.FindError = new PlatformNotSupportedException("Android 10 required");
        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => fixture.Publisher.PublishAsync(id, path));
        Assert.True(File.Exists(path));
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), $"unfold-gallery-{Guid.NewGuid():N}");
        public FakeStore Store { get; } = new();
        public ReactionGalleryPublisher Publisher { get; }
        public byte[] Content { get; } = CreateContent();

        public Fixture()
        {
            Directory.CreateDirectory(_directory);
            Publisher = new ReactionGalleryPublisher(Store);
        }

        public string CreateRecording(Guid id, byte[]? content = null)
        {
            var path = Path.Combine(_directory, $"reaction-{id:N}.mp4");
            File.WriteAllBytes(path, content ?? Content);
            return path;
        }

        public void Dispose()
        {
            foreach (var file in Directory.EnumerateFiles(_directory))
            {
                File.Delete(file);
            }
            Directory.Delete(_directory);
        }

        private static byte[] CreateContent()
        {
            using var stream = new MemoryStream();
            foreach (var type in new[] { "ftyp", "mdat", "moov" })
            {
                var header = new byte[8];
                BinaryPrimitives.WriteUInt32BigEndian(header, 12);
                System.Text.Encoding.ASCII.GetBytes(type).CopyTo(header, 4);
                stream.Write(header);
                stream.Write(new byte[] { 1, 2, 3, 4 });
            }
            return stream.ToArray();
        }
    }

    private sealed class FakeStore : IReactionGalleryStore
    {
        public sealed class StoredEntry(string uri)
        {
            public string Uri { get; } = uri;
            public bool IsPending { get; set; } = true;
            public byte[] Bytes { get; set; } = [];
        }

        public Dictionary<string, StoredEntry> Entries { get; } = new();
        public int Created { get; private set; }
        public bool CorruptRead { get; set; }
        public bool FailVerificationOnce { get; set; }
        public Exception? ValidationError { get; set; }
        public Exception? FindError { get; set; }

        public ReactionGalleryEntry? Find(string name)
        {
            if (FindError is not null) throw FindError;
            if (FailVerificationOnce && Entries.TryGetValue(name, out var published) && !published.IsPending)
            {
                FailVerificationOnce = false;
                throw new IOException("Verification unavailable");
            }
            return Entries.TryGetValue(name, out var entry)
                ? new ReactionGalleryEntry(entry.Uri, entry.IsPending) : null;
        }

        public ReactionGalleryEntry CreatePending(string name)
        {
            var entry = new StoredEntry($"content://test/{++Created}");
            Entries.Add(name, entry);
            return new ReactionGalleryEntry(entry.Uri, true);
        }

        public Stream OpenWrite(ReactionGalleryEntry entry) =>
            new WriteStream(bytes => Get(entry).Bytes = bytes);

        public Stream OpenRead(ReactionGalleryEntry entry)
        {
            var bytes = Get(entry).Bytes;
            return new MemoryStream(CorruptRead ? bytes[..^1] : bytes, writable: false);
        }

        public void Publish(ReactionGalleryEntry entry) => Get(entry).IsPending = false;
        public void ValidateVideo(string path)
        {
            if (ValidationError is not null) throw ValidationError;
        }

        private StoredEntry Get(ReactionGalleryEntry entry) =>
            Entries.Values.Single(item => item.Uri == entry.Uri);

        private sealed class WriteStream(Action<byte[]> save) : MemoryStream
        {
            protected override void Dispose(bool disposing)
            {
                if (disposing) save(ToArray());
                base.Dispose(disposing);
            }
        }
    }
}
