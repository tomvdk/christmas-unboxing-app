using ChristmasBox.Models;
using ChristmasBox.Services;

namespace ChristmasBox.Tests;

public sealed class ImportedVideoStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"christmasbox-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task EmptyPackagedCatalogAllowsImportingAndLoadingOwnVideos()
    {
        var service = new VideoCatalogService(
            () => Task.FromResult<Stream>(new MemoryStream("[]"u8.ToArray())),
            CreateStore());
        Assert.Empty(await service.LoadAsync());

        using var source = new MemoryStream(new byte[] { 1, 2, 3 });
        var imported = await service.ImportAsync(source, "Mijn cadeau",
            new Progress<VideoImportProgress>(), CancellationToken.None);

        Assert.Equal(imported, Assert.Single(await service.LoadAsync()));
    }

    [Fact]
    public async Task NullPackagedCatalogIsRejected()
    {
        var service = new VideoCatalogService(
            () => Task.FromResult<Stream>(new MemoryStream("null"u8.ToArray())),
            CreateStore());

        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync());
    }

    [Fact]
    public async Task ImportPersistsAndRenameAndDeleteDoNotChangeTheSource()
    {
        var bytes = new byte[] { 1, 2, 3, 4 };
        var store = CreateStore();
        using var source = new MemoryStream(bytes);

        var imported = await store.ImportAsync(source, " Cadeau ", Array.Empty<string>());
        var reloaded = await CreateStore().LoadAsync();
        Assert.Equal(imported, Assert.Single(reloaded));
        Assert.Equal("Cadeau", imported.Name);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(store.GetPath(imported)));

        var renamed = await store.RenameAsync(imported, "Nieuwe naam", Array.Empty<string>());
        Assert.Equal("Nieuwe naam", Assert.Single(await CreateStore().LoadAsync()).Name);
        await store.DeleteAsync(renamed);
        Assert.Empty(await CreateStore().LoadAsync());
        Assert.False(File.Exists(store.GetPath(renamed)));
        Assert.Equal(bytes, source.ToArray());
    }

    [Fact]
    public async Task ValidationFailureLeavesNoVideoOrCatalogEntry()
    {
        var store = CreateStore((_, _) => Task.FromException(new InvalidDataException("Geen video")));
        using var source = new MemoryStream(new byte[] { 1, 2 });

        await Assert.ThrowsAsync<InvalidDataException>(() => store.ImportAsync(source, "Cadeau", Array.Empty<string>()));

        Assert.Empty(await store.LoadAsync());
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task CancellationDuringValidationRemovesTheCompleteCopiedFile()
    {
        using var cancellation = new CancellationTokenSource();
        var store = CreateStore((_, token) =>
        {
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });
        using var source = new MemoryStream(new byte[] { 1, 2 });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            store.ImportAsync(source, "Cadeau", Array.Empty<string>(), cancellationToken: cancellation.Token));

        Assert.Empty(await store.LoadAsync());
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task InsufficientStorageDoesNotConsumeTheSource()
    {
        var store = new ImportedVideoStore(_directory, (_, _) => Task.CompletedTask, () => 10);
        using var source = new MemoryStream(new byte[] { 1, 2 });

        await Assert.ThrowsAsync<IOException>(() => store.ImportAsync(source, "Cadeau", Array.Empty<string>()));

        Assert.Equal(0, source.Position);
        Assert.Empty(await store.LoadAsync());
    }

    [Fact]
    public async Task UnknownLengthSourceIsStreamedAndRolledBackWhenStorageRunsOut()
    {
        var store = new ImportedVideoStore(_directory, (_, _) => Task.CompletedTask, () => 10 * 1024 * 1024 + 1);
        using var source = new NonSeekableStream(new byte[] { 1, 2 });

        await Assert.ThrowsAsync<IOException>(() => store.ImportAsync(source, "Cadeau", Array.Empty<string>()));

        Assert.Empty(await store.LoadAsync());
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task DuplicateDisplayNamesAreRejectedBeforeCopying()
    {
        var store = CreateStore();
        using var source = new MemoryStream(new byte[] { 1, 2 });

        await Assert.ThrowsAsync<InvalidDataException>(() => store.ImportAsync(source, " avicii ", new[] { "Avicii" }));

        Assert.Equal(0, source.Position);
    }

    [Fact]
    public async Task EmptySourceIsNotRegistered()
    {
        var store = CreateStore();
        using var source = new MemoryStream();

        await Assert.ThrowsAsync<InvalidDataException>(() => store.ImportAsync(source, "Cadeau", Array.Empty<string>()));

        Assert.Empty(await store.LoadAsync());
    }

    [Fact]
    public async Task LoadRecoversAnInterruptedDeleteAndRemovesAbandonedImports()
    {
        var store = CreateStore();
        using var source = new MemoryStream(new byte[] { 1, 2 });
        var video = await store.ImportAsync(source, "Cadeau", Array.Empty<string>());
        var path = store.GetPath(video);
        File.Move(path, path + ".deleting");
        var abandoned = Path.Combine(_directory, $"{Guid.NewGuid():N}.mp4.importing");
        await File.WriteAllBytesAsync(abandoned, new byte[] { 1 });

        Assert.Equal(video, Assert.Single(await CreateStore().LoadAsync()));
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".deleting"));
        Assert.False(File.Exists(abandoned));
    }

    [Fact]
    public async Task CatalogWriteFailureRollsBackTheVideoFile()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "videos.json"));
        var store = CreateStore();
        using var source = new MemoryStream(new byte[] { 1, 2 });

        var failure = await Record.ExceptionAsync(() => store.ImportAsync(source, "Cadeau", Array.Empty<string>()));
        Assert.True(failure is IOException or UnauthorizedAccessException);

        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task CorruptCatalogIsReportedInsteadOfReplacedByAnEmptyList()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(Path.Combine(_directory, "videos.json"), "not json");

        await Assert.ThrowsAsync<System.Text.Json.JsonException>(() => CreateStore().LoadAsync());

        Assert.Equal("not json", await File.ReadAllTextAsync(Path.Combine(_directory, "videos.json")));
    }

    private ImportedVideoStore CreateStore(Func<string, CancellationToken, Task>? validate = null) =>
        new(_directory, validate ?? ((_, _) => Task.CompletedTask), () => 1024L * 1024 * 1024);

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
