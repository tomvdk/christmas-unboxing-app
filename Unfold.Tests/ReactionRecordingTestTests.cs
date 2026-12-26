using System.Globalization;
using System.Xml.Linq;
using Unfold.Services;
using Unfold.Controls;
using Unfold;

namespace Unfold.Tests;

public sealed class ReactionRecordingTestTests
{
    [Fact]
    public void CameraPocEntryPointIsDebugOnlyAndIndependentOfLibraryState()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "Unfold", "Views", "ExperiencesPage.xaml.cs"));
        var source = File.ReadAllText(path);
        var guardStart = source.IndexOf("#if DEBUG", StringComparison.Ordinal);
        var guardEnd = source.IndexOf("#endif", guardStart, StringComparison.Ordinal);
        Assert.True(guardStart >= 0);
        Assert.True(guardEnd > guardStart);

        var entryPoint = source[guardStart..guardEnd];
        Assert.Contains("new Button { Text = \"Camera PoC\" }", entryPoint);
        Assert.Contains("HeaderActions.Children.Add(cameraPocButton)", entryPoint);
        Assert.DoesNotContain("IsEmpty", entryPoint);
    }

    [Fact]
    public void CameraPocShellRouteIsBlockedInReleaseBuilds()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var source = File.ReadAllText(Path.Combine(root, "Unfold", "AppShell.xaml.cs"));
        var guardStart = source.IndexOf("#if !DEBUG", StringComparison.Ordinal);
        var guardEnd = source.IndexOf("#endif", guardStart, StringComparison.Ordinal);
        Assert.True(guardStart >= 0);
        Assert.True(guardEnd > guardStart);

        var releaseGuard = source[guardStart..guardEnd];
        Assert.Contains("Navigating +=", releaseGuard);
        Assert.Contains("CameraPocRouteGuard.IsBlocked", releaseGuard);
        Assert.Contains("args.Cancel()", releaseGuard);

        var shell = File.ReadAllText(Path.Combine(root, "Unfold", "AppShell.xaml"));
        Assert.Contains("Route=\"CameraRecordingTestPage\"", shell);
    }

    [Theory]
    [InlineData("CameraRecordingTestPage", true)]
    [InlineData("//CameraRecordingTestPage", true)]
    [InlineData("//CameraRecordingTestPage?source=deep-link", true)]
    [InlineData("//mainpage/camerarecordingtestpage", true)]
    [InlineData("//ExperiencesPage", false)]
    [InlineData("//MainPage/CameraRecordingTestPageExtra", false)]
    public void CameraPocRouteGuardBlocksOnlyTheDiagnosticRoute(string target, bool expected)
    {
        Assert.Equal(expected, CameraPocRouteGuard.IsBlocked(target));
    }

    [Fact]
    public void ProductionPreviewDoesNotRequireTheTestLaunchFlag()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "Unfold", "Views", "MainPage.xaml.cs"));
        var source = File.ReadAllText(path);
        Assert.DoesNotContain("unfold_preview_test", source);
        var methodStart = source.IndexOf("private CameraRecordingPreview? GetReactionPreview()", StringComparison.Ordinal);
        Assert.True(methodStart >= 0);
        var methodEnd = source.IndexOf("private void OnReactionPreviewStateChanged", methodStart, StringComparison.Ordinal);
        Assert.True(methodEnd > methodStart);
        var method = source[methodStart..methodEnd];
        Assert.Contains("#if ANDROID", method);
        Assert.DoesNotContain("DEBUG", method);
        Assert.Contains("new CameraRecordingPreview()", method);
    }

    [Fact]
    public void ProductionReactionRecordingIsOffByDefault()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "Unfold", "Views", "MainPage.xaml"));
        var page = XDocument.Load(path);
        XNamespace maui = "http://schemas.microsoft.com/dotnet/2021/maui";
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2009/xaml";
        var checkbox = page.Descendants(maui + "CheckBox")
            .Single(element => (string?)element.Attribute(xaml + "Name") == "ReactionRecordingEnabled");

        Assert.NotEqual("True", (string?)checkbox.Attribute("IsChecked"));
    }

    [Fact]
    public void RecordingConsentDisclosesTheVisibleCameraPreview()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "Unfold", "Views", "MainPage.xaml"));
        var page = XDocument.Load(path);
        XNamespace maui = "http://schemas.microsoft.com/dotnet/2021/maui";
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2009/xaml";
        var checkbox = page.Descendants(maui + "CheckBox")
            .Single(element => (string?)element.Attribute(xaml + "Name") == "DeveloperRecordingConsent");
        var declaration = Assert.Single(checkbox.Parent!.Elements(maui + "Label"));

        Assert.Contains("weergave van het camerabeeld", (string?)declaration.Attribute("Text"));
    }

    [Fact]
    public void ProductionPreviewOverlayKeepsTheStopTargetAboveThePreview()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "Unfold", "Views", "MainPage.xaml"));
        var page = XDocument.Load(path);
        XNamespace maui = "http://schemas.microsoft.com/dotnet/2021/maui";
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2009/xaml";
        var frame = page.Descendants(maui + "Border")
            .Single(element => (string?)element.Attribute(xaml + "Name") == "ReactionPreviewFrame");
        var overlay = page.Descendants(maui + "Grid")
            .Single(element => (string?)element.Attribute(xaml + "Name") == "ReactionPreviewControls");
        var fallback = page.Descendants(maui + "Border")
            .Single(element => (string?)element.Attribute(xaml + "Name") == "RecordingIndicator");
        var layers = frame.Parent!.Elements().ToList();
        Assert.True(layers.IndexOf(frame) < layers.IndexOf(overlay));
        Assert.True(layers.IndexOf(overlay) < layers.IndexOf(fallback));
        Assert.Equal("False", (string?)overlay.Attribute("IsVisible"));
        Assert.NotEqual("True", (string?)overlay.Attribute("InputTransparent"));

        var dot = Assert.Single(overlay.Elements(maui + "Ellipse"));
        Assert.Equal("Red", (string?)dot.Attribute("Fill"));
        Assert.Equal("Start", (string?)dot.Attribute("HorizontalOptions"));
        Assert.Equal("Start", (string?)dot.Attribute("VerticalOptions"));

        var stop = Assert.Single(overlay.Elements(maui + "Button"));
        Assert.Equal("■", (string?)stop.Attribute("Text"));
        Assert.Equal("End", (string?)stop.Attribute("HorizontalOptions"));
        Assert.Equal("End", (string?)stop.Attribute("VerticalOptions"));
        Assert.Equal("OnStopReactionRecordingClicked", (string?)stop.Attribute("Clicked"));
        foreach (var dimension in new[] { "WidthRequest", "HeightRequest", "MinimumWidthRequest", "MinimumHeightRequest" })
        {
            Assert.True(double.Parse(stop.Attribute(dimension)!.Value, CultureInfo.InvariantCulture) >= 44);
        }

        var trigger = Assert.Single(fallback.Descendants(maui + "DataTrigger"));
        Assert.Contains("ReactionPreviewControls", trigger.Attribute("Binding")!.Value);
        Assert.Equal("True", (string?)trigger.Attribute("Value"));
        Assert.Contains(trigger.Elements(maui + "Setter"), setter =>
            (string?)setter.Attribute("Property") == "IsVisible" && (string?)setter.Attribute("Value") == "False");
    }

    [Fact]
    public void PreviewIsOptionalAndRequiresExplicitConsent()
    {
        var defaults = new ReactionRecordingOptions();
        Assert.Null(defaults.Preview);
        Assert.Null(defaults.ValidationError);

        var preview = new CameraRecordingPreview();
        Assert.NotNull(new ReactionRecordingOptions(Preview: preview).ValidationError);
        Assert.Null(new ReactionRecordingOptions(Preview: preview, PreviewConsent: true).ValidationError);
        Assert.NotNull(new ReactionRecordingOptions(
            ReactionRecordingMode.VideoWithAudio, Preview: preview, PreviewConsent: true).ValidationError);
    }

    [Fact]
    public void PreviewRejectsLateStartsAndStopsFromOtherSessions()
    {
        var preview = new CameraRecordingPreview();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        preview.Arm(first);
        Assert.False(preview.IsRecordingActive);
        preview.RecordingStarted(second);
        Assert.False(preview.IsRecordingActive);
        preview.RecordingStarted(first);
        Assert.True(preview.IsRecordingActive);
        preview.RecordingStopped(first);
        preview.RecordingStarted(first);
        Assert.False(preview.IsRecordingActive);
        preview.Arm(second);
        preview.RecordingStarted(second);
        preview.RecordingStopped(first);
        Assert.True(preview.IsRecordingActive);
    }

    [Fact]
    public void SurfaceLossHidesPreviewAndNotifiesItsOwnerOnce()
    {
        var preview = new CameraRecordingPreview();
        var session = Guid.NewGuid();
        var lost = new List<Guid>();
        preview.SurfaceLost += lost.Add;
        preview.Arm(session);
        preview.OnSurfaceLost();
        Assert.Empty(lost);
        preview.RecordingStarted(session);
        preview.OnSurfaceLost();
        preview.OnSurfaceLost();
        Assert.False(preview.IsRecordingActive);
        Assert.Equal(new[] { session }, lost);
        Assert.NotNull(preview.Error);
    }

    [Fact]
    public void StoppingRevokesTheSurfaceOnceAndRejectsLateStarts()
    {
        var preview = new CameraRecordingPreview();
        var session = Guid.NewGuid();
        var revoked = new List<Guid>();
        preview.SurfaceRevoked += revoked.Add;
        preview.Arm(session);
        preview.RecordingStarted(session);
        preview.RecordingStopped(session);
        preview.RecordingStopped(session);
        preview.RecordingStarted(session);
        Assert.False(preview.IsRecordingActive);
        Assert.Equal(new[] { session }, revoked);
    }

    [Fact]
    public async Task RecordingStartIsConfirmedBeforeCompletion()
    {
        var signals = new ReactionRecordingSignals();
        Assert.False(signals.Started.IsCompleted);
        signals.OnStarted();
        await signals.Started;
        Assert.False(signals.Finalized.IsCompleted);
        signals.OnFinalized("reaction.mp4", null);
        Assert.Equal("reaction.mp4", await signals.Finalized);
    }

    [Fact]
    public async Task RecordingFailureBeforeStartFailsBothOperations()
    {
        var signals = new ReactionRecordingSignals();
        var failure = new InvalidOperationException("camera failed");
        signals.OnFinalized("reaction.mp4", failure);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Started));
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Finalized));
    }

    [Fact]
    public async Task RecordingFailureAfterStartFailsFinalization()
    {
        var signals = new ReactionRecordingSignals();
        signals.OnStarted();
        var failure = new InvalidOperationException("camera disconnected");
        signals.OnFinalized("reaction.mp4", failure);
        await signals.Started;
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Finalized));
    }

    [Fact]
    public async Task FinalizationBeforeStartIsNotReportedAsSuccess()
    {
        var signals = new ReactionRecordingSignals();
        signals.OnFinalized("reaction.mp4", null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Started);
        await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Finalized);
    }

    [Fact]
    public async Task CancelledStartWaitDoesNotCancelFinalization()
    {
        var signals = new ReactionRecordingSignals();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => signals.Started.WaitAsync(cancellation.Token));
        signals.OnStarted();
        signals.OnFinalized("reaction.mp4", null);
        Assert.Equal("reaction.mp4", await signals.Finalized);
    }

    [Fact]
    public void LatestRecordingUsesMostRecentRecordingName()
    {
        var root = Path.Combine(Path.GetTempPath(), $"unfold-poc-{Guid.NewGuid():N}");
        try
        {
            Assert.Null(ReactionRecordingTestNaming.FindLatestRecording(root));
            var first = ReactionRecordingTestNaming.CreateRecordingPath(root, DateTimeOffset.UtcNow);
            var second = ReactionRecordingTestNaming.CreateRecordingPath(root, DateTimeOffset.UtcNow.AddSeconds(1));
            Directory.CreateDirectory(Path.GetDirectoryName(first)!);
            File.WriteAllText(second, "newer");
            File.WriteAllText(first, "older");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(first)!, "unrelated.mp4"), "ignored");

            Assert.Equal(second, ReactionRecordingTestNaming.FindLatestRecording(root));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void RecordingPathUsesPrivatePocDirectoryAndUniqueTimestamp()
    {
        var first = ReactionRecordingTestNaming.CreateRecordingPath(
            @"C:\Users\test\AppData",
            new DateTimeOffset(2026, 12, 24, 11, 49, 41, TimeSpan.FromHours(1))
                .AddMilliseconds(123));

        var second = ReactionRecordingTestNaming.CreateRecordingPath(
            @"C:\Users\test\AppData",
            new DateTimeOffset(2026, 12, 24, 11, 49, 41, TimeSpan.FromHours(1))
                .AddMilliseconds(124));

        Assert.Contains(Path.Combine("reactions", "poc"), first);
        Assert.EndsWith(".mp4", first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void RecordingPathRejectsMissingAppDataDirectory()
    {
        Assert.Throws<ArgumentException>(() =>
            ReactionRecordingTestNaming.CreateRecordingPath("", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordingPathsAreUniqueEvenAtTheSameTimestamp()
    {
        var timestamp = DateTimeOffset.UtcNow;
        var first = ReactionRecordingTestNaming.CreateRecordingPath("private", timestamp);
        var second = ReactionRecordingTestNaming.CreateRecordingPath("private", timestamp);

        Assert.NotEqual(first, second);
    }
}
