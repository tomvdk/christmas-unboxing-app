using ChristmasBox.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Plugin.BLE.Abstractions;
using Plugin.BLE.Abstractions.Contracts;
using Plugin.BLE.Abstractions.EventArgs;

namespace ChristmasBox.Tests;

public sealed class BluetoothServiceTests
{
    private readonly Mock<IBluetoothLE> _bluetooth = new();
    private readonly Mock<IAdapter> _adapter = new();
    private readonly Mock<IDevice> _first = new();
    private readonly Mock<IDevice> _second = new();
    private readonly Guid _firstId = Guid.NewGuid();
    private readonly Guid _secondId = Guid.NewGuid();
    private readonly BluetoothService _service;

    public BluetoothServiceTests()
    {
        _bluetooth.SetupGet(item => item.IsOn).Returns(true);
        _first.SetupGet(item => item.Id).Returns(_firstId);
        _second.SetupGet(item => item.Id).Returns(_secondId);
        _first.SetupGet(item => item.Name).Returns("ChristmasBox");
        _second.SetupGet(item => item.Name).Returns("ChristmasBox");
        _service = new BluetoothService(_bluetooth.Object, _adapter.Object, NullLogger<BluetoothService>.Instance);
        _adapter.Setup(item => item.StartScanningForDevicesAsync(
            It.IsAny<ScanFilterOptions>(), It.IsAny<Func<IDevice, bool>>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback<ScanFilterOptions, Func<IDevice, bool>, bool, CancellationToken>((_, _, _, _) =>
            {
                _adapter.Raise(item => item.DeviceDiscovered += null, new DeviceEventArgs { Device = _first.Object });
                _adapter.Raise(item => item.DeviceDiscovered += null, new DeviceEventArgs { Device = _second.Object });
            })
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task ScanUsesTheServiceFilterAndNeverAutomaticallyConnects()
    {
        var ids = new List<Guid>();
        _service.DeviceDiscovered += (_, device) => ids.Add(device.Id);

        await _service.ScanAsync();

        Assert.Equal(new[] { _firstId, _secondId }, ids);
        _adapter.Verify(item => item.StartScanningForDevicesAsync(
            It.Is<ScanFilterOptions>(options => options.ServiceUuids.Single() == Guid.Parse("09339724-f7dc-4a1e-a77d-0918459e7a24")),
            It.IsAny<Func<IDevice, bool>>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
        _adapter.Verify(item => item.ConnectToDeviceAsync(
            It.IsAny<IDevice>(), It.IsAny<ConnectParameters>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConnectsOnlyTheConfirmedDeviceAndRegistersNotifications()
    {
        var characteristic = ConfigureCompatibleDevice();
        await _service.ScanAsync();

        await _service.ConnectAsync(_secondId);

        Assert.True(_service.IsConnected);
        Assert.Equal(_secondId, _service.ConnectedDevice?.Id);
        _adapter.Verify(item => item.ConnectToDeviceAsync(
            _second.Object, It.IsAny<ConnectParameters>(), It.IsAny<CancellationToken>()), Times.Once);
        _adapter.Verify(item => item.ConnectToDeviceAsync(
            _first.Object, It.IsAny<ConnectParameters>(), It.IsAny<CancellationToken>()), Times.Never);
        characteristic.Verify(item => item.StartUpdatesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AnIncompatibleDeviceIsDisconnectedAndNeverReportedConnected()
    {
        _adapter.Setup(item => item.ConnectToDeviceAsync(
            _second.Object, It.IsAny<ConnectParameters>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var connectedStates = new List<bool>();
        _service.ConnectionStateChanged += (_, state) => connectedStates.Add(state);
        await _service.ScanAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ConnectAsync(_secondId));

        Assert.False(_service.IsConnected);
        Assert.DoesNotContain(true, connectedStates);
        _adapter.Verify(item => item.DisconnectDeviceAsync(_second.Object), Times.Once);
    }

    [Fact]
    public async Task ACancelledScanStopsTheAdapterAndDoesNotPublishLateResults()
    {
        using var cancellation = new CancellationTokenSource();
        _adapter.SetupGet(item => item.IsScanning).Returns(true);
        _adapter.Setup(item => item.StartScanningForDevicesAsync(
            It.IsAny<ScanFilterOptions>(), It.IsAny<Func<IDevice, bool>>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns<ScanFilterOptions, Func<IDevice, bool>, bool, CancellationToken>(async (_, _, _, token) =>
            {
                cancellation.Cancel();
                _adapter.Raise(item => item.DeviceDiscovered += null, new DeviceEventArgs { Device = _first.Object });
                await Task.Delay(Timeout.Infinite, token);
            });
        var published = false;
        _service.DeviceDiscovered += (_, _) => published = true;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.ScanAsync(cancellation.Token));

        Assert.False(published);
        _adapter.Verify(item => item.StopScanningForDevicesAsync(), Times.Once);
    }

    [Fact]
    public async Task ADisconnectAllowsTheSameDeviceToBeConnectedAgain()
    {
        ConfigureCompatibleDevice();
        await _service.ScanAsync();
        await _service.ConnectAsync(_secondId);

        _adapter.Raise(item => item.DeviceDisconnected += null, new DeviceEventArgs { Device = _second.Object });
        Assert.False(_service.IsConnected);
        await _service.ConnectAsync(_secondId);

        Assert.True(_service.IsConnected);
        _adapter.Verify(item => item.ConnectToDeviceAsync(
            _second.Object, It.IsAny<ConnectParameters>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task CancellationDuringNotificationSetupDoesNotLeaveAConnection()
    {
        using var cancellation = new CancellationTokenSource();
        var characteristic = ConfigureCompatibleDevice();
        characteristic.Setup(item => item.StartUpdatesAsync(It.IsAny<CancellationToken>()))
            .Returns<CancellationToken>(token =>
            {
                cancellation.Cancel();
                return Task.FromCanceled(token);
            });
        await _service.ScanAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.ConnectAsync(_secondId, cancellation.Token));

        Assert.False(_service.IsConnected);
        Assert.Null(_service.ConnectedDevice);
        _adapter.Verify(item => item.DisconnectDeviceAsync(_second.Object), Times.Once);
    }

    [Fact]
    public async Task ACharacteristicWithoutNotificationsIsRejected()
    {
        var characteristic = ConfigureCompatibleDevice();
        characteristic.SetupGet(item => item.CanUpdate).Returns(false);
        await _service.ScanAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ConnectAsync(_secondId));

        Assert.False(_service.IsConnected);
        characteristic.Verify(item => item.StartUpdatesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private Mock<ICharacteristic> ConfigureCompatibleDevice()
    {
        var service = new Mock<IService>();
        var characteristic = new Mock<ICharacteristic>();
        _second.SetupGet(item => item.State).Returns(DeviceState.Connected);
        _adapter.Setup(item => item.ConnectToDeviceAsync(
            _second.Object, It.IsAny<ConnectParameters>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _second.Setup(item => item.GetServiceAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(service.Object);
        service.Setup(item => item.GetCharacteristicAsync(It.IsAny<Guid>())).ReturnsAsync(characteristic.Object);
        characteristic.SetupGet(item => item.CanUpdate).Returns(true);
        characteristic.Setup(item => item.StartUpdatesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return characteristic;
    }
}
