namespace ChristmasBox.Controls;

internal sealed class WizardSwipeTracker
{
    private const float MinimumHorizontalDistance = 80;
    private const float VerticalScrollThreshold = 24;
    private float _startX;
    private float _startY;
    private bool _tracking;

    public void Start(float x, float y)
    {
        _startX = x;
        _startY = y;
        _tracking = true;
    }

    public void Move(float x, float y)
    {
        var horizontal = Math.Abs(x - _startX);
        var vertical = Math.Abs(y - _startY);
        if (vertical > VerticalScrollThreshold && vertical > horizontal)
        {
            Cancel();
        }
    }

    public int Finish(float x, float y)
    {
        if (!_tracking)
        {
            return 0;
        }

        Move(x, y);
        var horizontal = x - _startX;
        var vertical = Math.Abs(y - _startY);
        var direction = _tracking && Math.Abs(horizontal) >= MinimumHorizontalDistance
            && Math.Abs(horizontal) > vertical * 1.5f
            ? Math.Sign(horizontal)
            : 0;
        Cancel();
        return direction;
    }

    public void Cancel() => _tracking = false;
}
