using AndroidX.Camera.View;
using ChristmasBox.Controls;
using Microsoft.Maui.Handlers;

namespace ChristmasBox.Platforms.Android;

public sealed class CameraRecordingPreviewHandler : ViewHandler<CameraRecordingPreview, PreviewView>
{
    private AttachListener? _attachListener;
    public static readonly IPropertyMapper<CameraRecordingPreview, CameraRecordingPreviewHandler> PreviewMapper =
        new PropertyMapper<CameraRecordingPreview, CameraRecordingPreviewHandler>(ViewMapper);

    public CameraRecordingPreviewHandler() : base(PreviewMapper)
    {
    }

    protected override PreviewView CreatePlatformView()
    {
        var view = new PreviewView(Context);
        view.SetImplementationMode(PreviewView.ImplementationMode.Compatible
            ?? throw new InvalidOperationException("CameraX COMPATIBLE-modus is niet beschikbaar."));
        return view;
    }

    protected override void ConnectHandler(PreviewView platformView)
    {
        base.ConnectHandler(platformView);
        _attachListener = new AttachListener(() => VirtualView?.OnSurfaceLost());
        platformView.AddOnAttachStateChangeListener(_attachListener);
    }

    protected override void DisconnectHandler(PreviewView platformView)
    {
        VirtualView?.OnSurfaceLost();
        if (_attachListener is not null)
        {
            platformView.RemoveOnAttachStateChangeListener(_attachListener);
            _attachListener.Dispose();
            _attachListener = null;
        }
        base.DisconnectHandler(platformView);
    }

    private sealed class AttachListener(Action detached) : Java.Lang.Object, global::Android.Views.View.IOnAttachStateChangeListener
    {
        public void OnViewAttachedToWindow(global::Android.Views.View? view) { }
        public void OnViewDetachedFromWindow(global::Android.Views.View? view) => detached();
    }
}
