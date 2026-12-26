#if ANDROID
using System.Globalization;
using System.Runtime.Versioning;
using Android.Content;
using Android.OS;
using Android.Provider;
using ChristmasBox.Services;
using Uri = Android.Net.Uri;

namespace ChristmasBox;

internal sealed class MediaStoreReactionGalleryStore : IReactionGalleryStore
{
    private const string RelativePath = "Movies/Unfold/";

    public ReactionGalleryEntry? Find(string name)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            throw UnsupportedVersion();
        }
        return FindSupported(name);
    }

    [SupportedOSPlatform("android29.0")]
    private static ReactionGalleryEntry? FindSupported(string name)
    {
        var context = Android.App.Application.Context;
        var resolver = context.ContentResolver
            ?? throw new InvalidOperationException("MediaStore is niet beschikbaar.");
        var collection = MediaStore.Video.Media.ExternalContentUri
            ?? throw new InvalidOperationException("De videocollectie is niet beschikbaar.");
        var projection = new[] { IBaseColumns.Id, MediaStore.IMediaColumns.IsPending };
        var selection = $"{MediaStore.IMediaColumns.DisplayName} = ? AND {MediaStore.IMediaColumns.RelativePath} = ? AND {MediaStore.IMediaColumns.OwnerPackageName} = ?";
        var packageName = context.PackageName ?? throw new InvalidOperationException("De app-identiteit is niet beschikbaar.");
        var args = new[] { name, RelativePath, packageName };
        Android.Database.ICursor? cursor;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            using var query = new Bundle();
            query.PutString(ContentResolver.QueryArgSqlSelection, selection);
            query.PutStringArray(ContentResolver.QueryArgSqlSelectionArgs, args);
            query.PutInt(MediaStore.QueryArgMatchPending, (int)MediaStoreMatchBehavior.Include);
            cursor = resolver.Query(collection, projection, query, null);
        }
        else
        {
#pragma warning disable CS0618
            using var includingPending = MediaStore.SetIncludePending(collection);
#pragma warning restore CS0618
            cursor = resolver.Query(includingPending!, projection, selection, args, null);
        }

        using (cursor)
        {
            if (cursor is null)
            {
                throw new IOException("MediaStore kon niet worden doorzocht.");
            }
            if (!cursor.MoveToFirst())
            {
                return null;
            }
            var id = cursor.GetLong(cursor.GetColumnIndexOrThrow(IBaseColumns.Id));
            var pending = cursor.GetInt(cursor.GetColumnIndexOrThrow(MediaStore.IMediaColumns.IsPending)) != 0;
            if (cursor.MoveToNext())
            {
                throw new IOException("Meerdere galerij-opnames hebben dezelfde sessienaam.");
            }
            using var uri = ContentUris.WithAppendedId(collection, id);
            return new ReactionGalleryEntry(uri!.ToString()!, pending);
        }
    }

    public ReactionGalleryEntry CreatePending(string name)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            throw UnsupportedVersion();
        }
        return CreatePendingSupported(name);
    }

    [SupportedOSPlatform("android29.0")]
    private static ReactionGalleryEntry CreatePendingSupported(string name)
    {
        using var values = new ContentValues();
        values.Put(MediaStore.IMediaColumns.DisplayName, name);
        values.Put(MediaStore.IMediaColumns.MimeType, "video/mp4");
        values.Put(MediaStore.IMediaColumns.RelativePath, RelativePath);
        values.Put(MediaStore.IMediaColumns.IsPending, 1);
        var resolver = Android.App.Application.Context.ContentResolver
            ?? throw new InvalidOperationException("MediaStore is niet beschikbaar.");
        using var uri = resolver.Insert(MediaStore.Video.Media.ExternalContentUri!, values)
            ?? throw new IOException("MediaStore kon de opname niet aanmaken.");
        return new ReactionGalleryEntry(uri.ToString()!, true);
    }

    public Stream OpenWrite(ReactionGalleryEntry entry)
    {
        using var uri = Uri.Parse(entry.Uri) ?? throw new IOException("Ongeldig galerij-adres.");
        return Android.App.Application.Context.ContentResolver?.OpenOutputStream(uri, "rwt")
            ?? throw new IOException("De galerij-opname kon niet worden geschreven.");
    }

    public Stream OpenRead(ReactionGalleryEntry entry)
    {
        using var uri = Uri.Parse(entry.Uri) ?? throw new IOException("Ongeldig galerij-adres.");
        return Android.App.Application.Context.ContentResolver?.OpenInputStream(uri)
            ?? throw new IOException("De galerij-opname kon niet worden gecontroleerd.");
    }

    public void Publish(ReactionGalleryEntry entry)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            throw UnsupportedVersion();
        }
        PublishSupported(entry);
    }

    [SupportedOSPlatform("android29.0")]
    private static void PublishSupported(ReactionGalleryEntry entry)
    {
        using var uri = Uri.Parse(entry.Uri) ?? throw new IOException("Ongeldig galerij-adres.");
        using var values = new ContentValues();
        values.Put(MediaStore.IMediaColumns.IsPending, 0);
        var resolver = Android.App.Application.Context.ContentResolver
            ?? throw new InvalidOperationException("MediaStore is niet beschikbaar.");
        if (resolver.Update(uri, values, null, null) != 1)
        {
            throw new IOException("MediaStore kon de opname niet publiceren.");
        }
    }

    public void ValidateVideo(string path)
    {
        using var metadata = new Android.Media.MediaMetadataRetriever();
        metadata.SetDataSource(path);
        if (!long.TryParse(metadata.ExtractMetadata(Android.Media.MetadataKey.Duration), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var duration) || duration <= 0
            || !int.TryParse(metadata.ExtractMetadata(Android.Media.MetadataKey.VideoWidth), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var width) || width <= 0
            || !int.TryParse(metadata.ExtractMetadata(Android.Media.MetadataKey.VideoHeight), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var height) || height <= 0)
        {
            throw new InvalidDataException("De opname bevat geen geldige video met een duur.");
        }
    }

    private static PlatformNotSupportedException UnsupportedVersion() =>
        new("Automatisch opslaan in de galerij vereist Android 10 of hoger; de opname blijft privé bewaard.");
}
#endif
