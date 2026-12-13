using ChristmasBox.Models;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Storage;
using Moq;
using SavedExperience = ChristmasBox.Models.Library.ExperienceDefinition;

namespace ChristmasBox.Tests;

public sealed class ExperienceLibraryTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"unfold-experiences-{Guid.NewGuid():N}");

    [Theory]
    [InlineData("bundled:gift.mp4", "Meegeleverde video")]
    [InlineData("imported:gift.mp4", "Geïmporteerde video")]
    [InlineData("imported:missing.mp4", "Video niet beschikbaar")]
    public async Task DetailResolvesTheSavedVideoAndDisplaysEnding(string videoId, string expectedName)
    {
        var now = DateTimeOffset.UtcNow;
        var experience = new SavedExperience(Guid.NewGuid(), "Voor mama", ThemeCategory.Christmas,
            ThemeVariant.Cozy, videoId, "Vrolijk kerstfeest", "Voor jou", now, now);
        var registry = new ThemeRegistry();
        var card = new ExperienceCardViewModel(experience, registry.Get(experience.ThemeCategory, experience.ThemeVariant));
        var videos = new Mock<IVideoCatalogService>();
        videos.Setup(service => service.LoadAsync()).ReturnsAsync([
            new VideoOption("Meegeleverde video", "gift.mp4"),
            new VideoOption("Geïmporteerde video", "gift.mp4", true)
        ]);
        var detail = new ExperienceDetailViewModel(card, videos.Object);

        await detail.LoadVideoAsync();

        Assert.Equal(expectedName, detail.VideoName);
        Assert.Equal("Voor mama", detail.Card.Name);
        Assert.Equal("Vrolijk kerstfeest", detail.EndingTitle);
        Assert.Equal("Voor jou", detail.EndingMessage);
    }

    [Fact]
    public void DetailDisplaysPlaceholderForMissingEnding()
    {
        var now = DateTimeOffset.UtcNow;
        var experience = new SavedExperience(Guid.NewGuid(), "Gift", ThemeCategory.Christmas,
            ThemeVariant.Cozy, "bundled:gift.mp4", "", "  ", now, now);
        var registry = new ThemeRegistry();
        var card = new ExperienceCardViewModel(experience, registry.Get(experience.ThemeCategory, experience.ThemeVariant));
        var detail = new ExperienceDetailViewModel(card, Mock.Of<IVideoCatalogService>());

        Assert.Equal("Geen titel", detail.EndingTitle);
        Assert.Equal("Geen boodschap", detail.EndingMessage);
    }

    [Fact]
    public async Task RepositoryPersistsUpdatesDuplicatesAndDeletesWithoutRemovingOriginal()
    {
        var repository = new ExperienceRepository(_directory);
        var now = DateTimeOffset.UtcNow;
        var original = new SavedExperience(Guid.NewGuid(), "Voor mama", ThemeCategory.Christmas,
            ThemeVariant.Cozy, "imported:gift.mp4", "Vrolijk kerstfeest", "Voor jou 🎁",
            now, now, PlaybackOrientation.Landscape);
        await repository.SaveAsync(original);
        var library = new ExperiencesViewModel(new ExperienceRepository(_directory), new ThemeRegistry());
        await library.LoadAsync();
        await library.DuplicateAsync(original);

        var copies = await repository.LoadAsync();
        var copy = Assert.Single(copies, item => item.Id != original.Id);
        Assert.Equal("Voor mama (Kopie)", copy.Name);
        Assert.Equal(original.VideoId, copy.VideoId);
        Assert.Equal(original.PlaybackOrientation, copy.PlaybackOrientation);
        Assert.Equal(original.EndingMessage, copy.EndingMessage);

        var updated = original with { Name = "Voor moeder", LastModifiedAt = now.AddMinutes(1) };
        await repository.SaveAsync(updated);
        await repository.DeleteAsync(copy.Id);
        Assert.Equal(updated, Assert.Single(await repository.LoadAsync()));
    }

    [Fact]
    public async Task CorruptLibraryIsNotOverwritten()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "experiences.json");
        await File.WriteAllTextAsync(path, "{broken");
        var repository = new ExperienceRepository(_directory);
        var now = DateTimeOffset.UtcNow;
        var experience = new SavedExperience(Guid.NewGuid(), "Gift", ThemeCategory.Christmas,
            ThemeVariant.Cozy, "bundled:gift.mp4", "", "", now, now);

        await Assert.ThrowsAsync<System.Text.Json.JsonException>(() => repository.SaveAsync(experience));
        Assert.Equal("{broken", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task EditingRestoresValuesAndPreservesIdentityAndCreationTime()
    {
        var preferences = Mock.Of<IPreferences>();
        var registry = new ThemeRegistry();
        var themes = new ThemeManager(registry, preferences, NullLogger<ThemeManager>.Instance);
        var video = new VideoOption("Gift", "gift.mp4", true);
        var videos = new Mock<IVideoCatalogService>();
        videos.Setup(service => service.LoadAsync()).ReturnsAsync([video]);
        var main = new MainViewModel(Mock.Of<IBluetoothService>(), videos.Object, themes);
        var wizard = new ExperienceWizardViewModel(main, themes, registry);
        var now = DateTimeOffset.UtcNow.AddDays(-1);
        var original = new SavedExperience(Guid.NewGuid(), "Emma", ThemeCategory.Birthday,
            ThemeVariant.Party, "imported:gift.mp4", "Hi", "Surprise!", now, now,
            PlaybackOrientation.Landscape);

        await wizard.InitializeAsync(original);
        Assert.Equal(ThemeCategory.Birthday, main.SelectedThemeCategory);
        Assert.Equal(ThemeVariant.Party, main.SelectedThemeVariant);
        Assert.Equal(video, main.SelectedVideo);
        Assert.Equal("Surprise!", main.EndingMessage);
        Assert.Equal(PlaybackOrientation.Landscape, main.SelectedPlaybackOrientation);
        videos.Verify(service => service.GetOrientationAsync(It.IsAny<string>()), Times.Never);

        wizard.CurrentStep = WizardStep.Summary;
        wizard.ExperienceName = "Emma updated";
        var updated = wizard.CreateDefinition();
        Assert.Equal(original.Id, updated.Id);
        Assert.Equal(original.CreatedAt, updated.CreatedAt);
        Assert.Equal("Emma updated", updated.Name);

        await wizard.InitializeAsync(null);
        Assert.Equal(string.Empty, wizard.ExperienceName);
        Assert.Null(main.SelectedVideo);
        Assert.NotEqual(original.EndingMessage, main.EndingMessage);
        Assert.Equal(PlaybackOrientation.Portrait, main.SelectedPlaybackOrientation);
    }

    [Fact]
    public async Task MissingVideoMustBeReplacedBeforeSaving()
    {
        var preferences = Mock.Of<IPreferences>();
        var registry = new ThemeRegistry();
        var themes = new ThemeManager(registry, preferences, NullLogger<ThemeManager>.Instance);
        var videos = new Mock<IVideoCatalogService>();
        videos.Setup(service => service.LoadAsync()).ReturnsAsync([]);
        var main = new MainViewModel(Mock.Of<IBluetoothService>(), videos.Object, themes);
        var wizard = new ExperienceWizardViewModel(main, themes, registry);
        var now = DateTimeOffset.UtcNow;
        var saved = new SavedExperience(Guid.NewGuid(), "Gift", ThemeCategory.Christmas,
            ThemeVariant.Cozy, "imported:missing.mp4", "", "", now, now);

        await wizard.InitializeAsync(saved);
        wizard.CurrentStep = WizardStep.Summary;
        Assert.Null(main.SelectedVideo);
        Assert.False(wizard.CanSave);
        Assert.Contains("niet beschikbaar", main.StatusText);
    }

    [Fact]
    public async Task SavedExperienceCanEnterReadyModeOnlyWithConnectionAndPreparedVideo()
    {
        var preferences = Mock.Of<IPreferences>();
        var registry = new ThemeRegistry();
        var themes = new ThemeManager(registry, preferences, NullLogger<ThemeManager>.Instance);
        var video = new VideoOption("Gift", "gift.mp4", true);
        var videos = new Mock<IVideoCatalogService>();
        videos.Setup(service => service.LoadAsync()).ReturnsAsync([video]);
        var connected = false;
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(() => connected);
        var main = new MainViewModel(bluetooth.Object, videos.Object, themes);
        var wizard = new ExperienceWizardViewModel(main, themes, registry);
        var now = DateTimeOffset.UtcNow;
        var saved = new SavedExperience(Guid.NewGuid(), "Emma", ThemeCategory.Birthday,
            ThemeVariant.Party, "imported:gift.mp4", "Hi", "Surprise!", now, now,
            PlaybackOrientation.Landscape);

        await wizard.InitializeAsync(saved);
        main.RefreshConnection();
        Assert.False(main.SetReadyForBoxingCommand.CanExecute(null));
        connected = true;
        main.RefreshConnection();
        Assert.False(main.SetReadyForBoxingCommand.CanExecute(null));
        main.ReportVideoPrepared(video);
        Assert.True(main.SetReadyForBoxingCommand.CanExecute(null));

        main.SetReadyForBoxingCommand.Execute(null);

        Assert.True(main.IsReadyScreenVisible);
        Assert.Equal("Birthday.Party", main.CurrentExperience?.Theme.Id);
        Assert.Equal("Hi", main.CurrentExperience?.EndingTitle);
        Assert.Equal("Surprise!", main.CurrentExperience?.EndingMessage);
        Assert.Equal(PlaybackOrientation.Landscape, main.SelectedPlaybackOrientation);
    }

    [Fact]
    public void PreparationCanContinueOnlyAfterConnectingAndNotWhileConnecting()
    {
        var connected = false;
        var device = new BleDeviceOption(Guid.NewGuid(), "Unfold Box", -50);
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(() => connected);
        bluetooth.SetupGet(service => service.ConnectedDevice).Returns(() => connected ? device : null);
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance);
        selection.IsPreparing = true;
        var notifications = new List<string?>();
        selection.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);

        selection.RefreshConnection();
        Assert.False(selection.CanContinue);
        Assert.True(selection.ShowSelectionControls);
        Assert.False(selection.ShowConnectedDevice);
        Assert.False(selection.ShowChangeDevice);

        connected = true;
        selection.RefreshConnection();
        Assert.True(selection.CanContinue);
        Assert.Equal(device, selection.ConnectedDevice);
        Assert.False(selection.ShowSelectionControls);
        Assert.True(selection.ShowConnectedDevice);
        Assert.True(selection.ShowChangeDevice);
        selection.BeginDeviceChange();
        Assert.False(selection.CanContinue);
        Assert.True(selection.ShowSelectionControls);
        Assert.False(selection.ShowConnectedDevice);
        Assert.False(selection.ShowChangeDevice);
        selection.CancelDeviceChange();
        Assert.True(selection.CanContinue);
        Assert.False(selection.ShowSelectionControls);
        Assert.True(selection.ShowConnectedDevice);
        notifications.Clear();
        selection.IsConnecting = true;
        Assert.False(selection.CanContinue);
        Assert.Contains(nameof(selection.CanContinue), notifications);
        notifications.Clear();
        selection.IsConnecting = false;
        Assert.True(selection.CanContinue);
        Assert.Contains(nameof(selection.CanContinue), notifications);

        connected = false;
        selection.RefreshConnection();
        Assert.False(selection.CanContinue);
        Assert.Null(selection.ConnectedDevice);
        Assert.True(selection.ShowSelectionControls);
        Assert.False(selection.ShowConnectedDevice);
        Assert.False(selection.ShowChangeDevice);
    }

    [Fact]
    public async Task ConnectingAnotherDeviceReturnsToConnectedState()
    {
        var oldDevice = new BleDeviceOption(Guid.NewGuid(), "Eerste doos", -50);
        var newDevice = new BleDeviceOption(Guid.NewGuid(), "Tweede doos", -40);
        var connectedDevice = oldDevice;
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(true);
        bluetooth.SetupGet(service => service.ConnectedDevice).Returns(() => connectedDevice);
        bluetooth.Setup(service => service.ConnectAsync(newDevice.Id, It.IsAny<CancellationToken>()))
            .Returns<Guid, CancellationToken>((_, _) =>
            {
                connectedDevice = newDevice;
                return Task.CompletedTask;
            });
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance) { IsPreparing = true };
        selection.Connected += (_, _) => selection.RefreshConnection();
        selection.RefreshConnection();
        selection.BeginDeviceChange();

        await selection.SelectDeviceCommand.ExecuteAsync(newDevice);

        Assert.True(selection.CanContinue);
        Assert.False(selection.ShowSelectionControls);
        Assert.True(selection.ShowConnectedDevice);
        Assert.Equal(newDevice, selection.ConnectedDevice);
        bluetooth.Verify(service => service.ConnectAsync(newDevice.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TappingDeviceAgainRetriesAfterConnectionFailure()
    {
        var connected = false;
        var attempts = 0;
        var device = new BleDeviceOption(Guid.NewGuid(), "Unfold Box", -50);
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(() => connected);
        bluetooth.SetupGet(service => service.ConnectedDevice).Returns(() => connected ? device : null);
        bluetooth.Setup(service => service.ConnectAsync(device.Id, It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                if (++attempts == 1)
                {
                    return Task.FromException(new InvalidOperationException("Bluetoothfout"));
                }
                connected = true;
                return Task.CompletedTask;
            });
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance) { IsPreparing = true };
        var connectionEvents = 0;
        selection.Connected += (_, _) =>
        {
            connectionEvents++;
            selection.RefreshConnection();
        };

        await selection.SelectDeviceCommand.ExecuteAsync(device);
        Assert.Contains("Bluetoothfout", selection.StatusText);
        Assert.False(selection.ShowConnectedDevice);
        Assert.Equal(0, connectionEvents);

        await selection.SelectDeviceCommand.ExecuteAsync(device);
        Assert.Equal(1, connectionEvents);
        Assert.True(selection.ShowConnectedDevice);
        Assert.Equal(device, selection.ConnectedDevice);
        Assert.True(selection.CanContinue);
        bluetooth.Verify(service => service.ConnectAsync(device.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task TappingAnotherDeviceWhileConnectingDoesNotStartAnotherConnection()
    {
        var first = new BleDeviceOption(Guid.NewGuid(), "Eerste doos", -50);
        var second = new BleDeviceOption(Guid.NewGuid(), "Tweede doos", -40);
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.Setup(service => service.ConnectAsync(first.Id, It.IsAny<CancellationToken>()))
            .Returns(pending.Task);
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance) { IsPreparing = true };

        var connecting = selection.SelectDeviceCommand.ExecuteAsync(first);
        await selection.SelectDeviceCommand.ExecuteAsync(second);
        pending.SetResult();
        await connecting;

        bluetooth.Verify(service => service.ConnectAsync(first.Id, It.IsAny<CancellationToken>()), Times.Once);
        bluetooth.Verify(service => service.ConnectAsync(second.Id, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DisconnectDisablesPreparationUntilConnectionIsClosed()
    {
        var connected = true;
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(() => connected);
        bluetooth.Setup(service => service.DisconnectAsync()).Returns(async () =>
        {
            await pending.Task;
            connected = false;
        });
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance) { IsPreparing = true };
        selection.RefreshConnection();

        var disconnect = selection.DisconnectCommand.ExecuteAsync(null);
        Assert.True(selection.IsDisconnecting);
        Assert.False(selection.CanContinue);
        Assert.False(selection.CanCancelPreparation);
        Assert.False(selection.DisconnectCommand.CanExecute(null));

        pending.SetResult();
        await disconnect;

        Assert.False(selection.IsConnected);
        Assert.True(selection.ShowSelectionControls);
        Assert.True(selection.CanCancelPreparation);
        Assert.False(selection.HasDisconnectError);
        Assert.Contains("Verbinding verbroken", selection.StatusText);
        bluetooth.Verify(service => service.DisconnectAsync(), Times.Once);
    }

    [Fact]
    public async Task DisconnectFailureIsVisibleAndDoesNotPretendToSucceed()
    {
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(true);
        bluetooth.Setup(service => service.DisconnectAsync())
            .ThrowsAsync(new InvalidOperationException("Bluetoothfout"));
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance) { IsPreparing = true };
        selection.RefreshConnection();

        await selection.DisconnectCommand.ExecuteAsync(null);

        Assert.True(selection.IsConnected);
        Assert.True(selection.CanContinue);
        Assert.True(selection.HasDisconnectError);
        Assert.Contains("Bluetoothfout", selection.DisconnectError);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellingPreparationDisconnectsOnlyWhenConnected(bool initiallyConnected)
    {
        var connected = initiallyConnected;
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(() => connected);
        bluetooth.Setup(service => service.DisconnectAsync()).Returns(() =>
        {
            connected = false;
            return Task.CompletedTask;
        });
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance) { IsPreparing = true };
        selection.RefreshConnection();

        Assert.True(await selection.CancelPreparationAsync());

        Assert.False(selection.IsConnected);
        bluetooth.Verify(service => service.DisconnectAsync(), initiallyConnected ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task CancellingPreparationWaitsForConnectingAndDisconnects()
    {
        var connected = false;
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var device = new BleDeviceOption(Guid.NewGuid(), "Unfold Box", -50);
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(() => connected);
        bluetooth.Setup(service => service.ConnectAsync(device.Id, It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await pending.Task;
                connected = true;
            });
        bluetooth.Setup(service => service.DisconnectAsync()).Returns(() =>
        {
            connected = false;
            return Task.CompletedTask;
        });
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance) { IsPreparing = true };

        var connecting = selection.SelectDeviceCommand.ExecuteAsync(device);
        var cancelling = selection.CancelPreparationAsync();
        Assert.False(cancelling.IsCompleted);
        Assert.False(selection.CanCancelPreparation);
        pending.SetResult();

        Assert.True(await cancelling);
        await connecting;
        Assert.False(connected);
        bluetooth.Verify(service => service.DisconnectAsync(), Times.Once);
    }

    [Fact]
    public async Task CancellingPreparationReportsDisconnectFailure()
    {
        var bluetooth = new Mock<IBluetoothService>();
        bluetooth.SetupGet(service => service.IsConnected).Returns(true);
        bluetooth.Setup(service => service.DisconnectAsync())
            .ThrowsAsync(new InvalidOperationException("Bluetoothfout"));
        var selection = new DeviceSelectionViewModel(bluetooth.Object,
            NullLogger<DeviceSelectionViewModel>.Instance) { IsPreparing = true };
        selection.RefreshConnection();

        Assert.False(await selection.CancelPreparationAsync());

        Assert.True(selection.IsConnected);
        Assert.Contains("Bluetoothfout", selection.DisconnectError);
        Assert.True(selection.CanCancelPreparation);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
