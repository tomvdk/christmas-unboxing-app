using System.ComponentModel;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.Logging;

namespace ChristmasBox.Services;

internal sealed class UnboxingVolumeSession : IDisposable
{
    private readonly MainViewModel _model;
    private readonly Func<int> _getVolume;
    private readonly Func<int> _getMaximumVolume;
    private readonly Action<int> _setVolume;
    private readonly ILogger _logger;
    private readonly object _sync = new();
    private Adjustment? _adjustment;
    private long _generation;
    private bool _disposed;

    public UnboxingVolumeSession(MainViewModel model, Func<int> getVolume,
        Func<int> getMaximumVolume, Action<int> setVolume, ILogger logger)
    {
        _model = model;
        _getVolume = getVolume;
        _getMaximumVolume = getMaximumVolume;
        _setVolume = setVolume;
        _logger = logger;
        _model.BoxClosed += OnBoxClosed;
        _model.PropertyChanged += OnPropertyChanged;
    }

    public long Begin()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_adjustment is { } existing)
            {
                return existing.Generation;
            }

            var original = _getVolume();
            var maximum = _getMaximumVolume();
            ArgumentOutOfRangeException.ThrowIfNegative(maximum);
            ArgumentOutOfRangeException.ThrowIfNegative(original);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(original, maximum);
            var target = Math.Clamp((int)Math.Ceiling(maximum * 0.70), 0, maximum);
            var changed = original != target;
            if (changed)
            {
                _setVolume(target);
                var applied = _getVolume();
                if (applied != target)
                {
                    throw new InvalidOperationException("Het mediavolume kon niet op 70% worden ingesteld.");
                }
            }

            var generation = ++_generation;
            _adjustment = new Adjustment(generation, original, target, changed);
            return generation;
        }
    }

    public void End(long generation)
    {
        lock (_sync)
        {
            if (_adjustment is not { } adjustment || adjustment.Generation != generation)
            {
                return;
            }

            _adjustment = null;
            if (!adjustment.Changed)
            {
                return;
            }

            try
            {
                if (_getVolume() != adjustment.Applied)
                {
                    return;
                }

                _setVolume(adjustment.Original);
                if (_getVolume() != adjustment.Original)
                {
                    throw new InvalidOperationException("Het oorspronkelijke mediavolume kon niet worden hersteld.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Het oorspronkelijke mediavolume herstellen is mislukt.");
            }
        }
    }

    public void EndActive()
    {
        lock (_sync)
        {
            if (_adjustment is { } adjustment)
            {
                End(adjustment.Generation);
            }
        }
    }

    private void OnBoxClosed(object? sender, EventArgs e) => EndActive();

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsReadyForBoxing) && !_model.IsReadyForBoxing)
        {
            EndActive();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _model.BoxClosed -= OnBoxClosed;
            _model.PropertyChanged -= OnPropertyChanged;
            EndActive();
        }
    }

    private sealed record Adjustment(long Generation, int Original, int Applied, bool Changed);
}
