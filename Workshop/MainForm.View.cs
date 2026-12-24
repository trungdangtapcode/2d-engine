using System.Numerics;
using Engine2D.Graphics;
using Engine2D.Runtime;

namespace Workshop;

public partial class MainForm
{
    private GraphicsViewport? view;
    private readonly Dictionary<string, TextureHandle> textures = new(StringComparer.OrdinalIgnoreCase);
    private bool previewFailed;
    private RendererBackend? previewOverride;
    private RendererBackend PreviewBackend => previewOverride ??
        Enum.Parse<RendererBackend>(doc!.Workspace.Settings.Graphics.Backend);
    private SceneView freeView;
    private float zoom => CurrentView.Zoom;
    private Vector2 Pixels => new(view!.Width, view.Height);
    private Camera2D SceneCamera => CurrentView.Project(boundCamera is null ? doc!.Scene.Size : doc!.GameSize, Pixels);
    private (SceneView Start, Vector2 Press)? pan;
    private bool Navigating => drag is not null || pan is not null;
    private SceneDrag? drag;
    private SceneTool tool = SceneTool.Move;
    private DragHandle hover;
    private bool gridVisible;

    private void SetTool(SceneTool next)
    {
        if (busy || Navigating || view is null || boundCamera != null) return;
        tool = next;
        ResetPointer();
        UpdateToolBar();
        pnlScene.Focus();
        RefreshPreview();
    }

    private void UpdateToolBar()
    {
        toolBar.Enabled = !busy && view != null && boundCamera is null;
        WorkshopTheme.StyleTool(btnSelect, tool == SceneTool.Select);
        WorkshopTheme.StyleTool(btnMove, tool == SceneTool.Move);
        WorkshopTheme.StyleTool(btnRotate, tool == SceneTool.Rotate);
        WorkshopTheme.StyleTool(btnResize, tool == SceneTool.Resize);
        UpdateToolHint();
    }

    private void UpdateToolHint()
    {
        lblSnap.Text = boundCamera != null ? "Free View to edit" : tool switch
        {
            SceneTool.Select => "Click to select",
            SceneTool.Rotate => doc?.Selected is { } item
                ? $"{float.RadiansToDegrees(item.RotationRadians):0.#}°   Ctrl: 15°" : "Ctrl: 15°",
            _ => $"Ctrl: {Gizmo.GridStep} units"
        };
    }

    private void FrameScene(bool selected)
    {
        if (busy || doc is null || view is null || Navigating) return;
        if (selected && doc.Selected is null) return;
        if (boundCamera is not null)
        {
            cmbView.SelectedIndex = 0;
            BindCamera();
        }
        if (selected)
        {
            if (doc.Selected is not { } item) return;
            float c = MathF.Abs(MathF.Cos(item.RotationRadians)), s = MathF.Abs(MathF.Sin(item.RotationRadians));
            var bounds = c * item.WorldSize + s * new Vector2(item.WorldSize.Y, item.WorldSize.X);
            if (item.Camera is not null) bounds = doc.GameSize / item.Camera.Zoom;
            freeView = SceneView.Frame(doc.Center(item), bounds, doc.Scene.Size, Pixels);
        }
        else freeView = SceneView.Fit(doc.Scene.Size);
        UpdateZoomButtons();
        RefreshPreview();
    }

    private void ZoomAtPointer(MouseEventArgs e)
    {
        if (e is HandledMouseEventArgs args) args.Handled = true;
        if (view is null || !pnlScene.ClientRectangle.Contains(e.Location)) return;
        float value = Math.Clamp(zoom * MathF.Pow(1.25f, e.Delta / 120f), ZoomFloor, ZoomCeiling);
        SetZoom(value, new Vector2(e.X, e.Y) - Pixels / 2);
    }

    private float ZoomFloor => boundCamera is null ? Preview.MinZoom : (float)numCameraZoom.Minimum;
    private float ZoomCeiling => boundCamera is null ? Preview.MaxZoom : (float)numCameraZoom.Maximum;
    private float ZoomStep(bool zoomIn) => Preview.ZoomStep(zoom, zoomIn, ZoomFloor, ZoomCeiling);

    private void SetZoom(float value, Vector2 offset = default)
    {
        if (busy || doc is null || view is null || Navigating || !CanNavigate || zoom == value) return;
        ApplyNavigation(CurrentView.ZoomAt(value, offset, SceneCamera.Zoom));
    }

    private void PanTo(Vector2 pixel)
    {
        if (pan is not { } gesture) return;
        panPreview = gesture.Start.Pan(pixel - gesture.Press, SceneCamera.Zoom);
        RefreshPreview();
    }

    private void UpdateZoomButtons()
    {
        UpdateToolBar();
        bool enabled = !busy && view is not null && pnlScene.Visible;
        cmbView.Enabled = enabled && cmbView.Items.Count > 1;
        chkLockCamera.Enabled = enabled && boundCamera is not null;
        btnAlignCamera.Enabled = enabled && boundCamera is null && doc?.Selected is { Enabled: true, Camera: not null };
        btnMinus.Enabled = enabled && CanNavigate && zoom > ZoomFloor;
        btnPlus.Enabled = enabled && CanNavigate && zoom < ZoomCeiling;
        btnZoom.Enabled = enabled && doc is not null && (boundCamera is not null || freeView != SceneView.Fit(doc.Scene.Size));
        btnZoom.Text = $"{zoom * 100:0}%";
    }

    private void UpdateViewport()
    {
        CancelDrag();
        if (!pnlScene.Visible)
            lblCameraPreview.Visible = pnlCameraPreview.Visible = false;
        RefreshPreview();
        UpdateZoomButtons();
    }

    private void RefreshPreview()
    {
        var size = pnlScene.ClientSize;
        if (doc is null || previewFailed || !pnlScene.IsHandleCreated || !pnlScene.Visible ||
            size.Width < 1 || size.Height < 1 || Disposing || IsDisposed) return;

        try
        {
            if (view is null)
            {
                view = new GraphicsViewport(pnlScene.Handle, PreviewBackend, size.Width, size.Height);
                var color = doc.Workspace.Settings.Graphics.ClearColor!;
                view.ClearColor = new(color[0], color[1], color[2], color[3]);
                view.PointerButtonChanged += ViewPointerButtonChanged;
                view.PointerDragged += ViewPointerDragged;
                view.PointerMoved += ViewPointerMoved;
                view.PointerLeft += ViewPointerLeft;
                view.EnablePointerCapture();
                UpdateZoomButtons();
                lblSceneStatus.Visible = false;
                previewMenu.Text = $"Preview · {view.Backend}";
                output.AppendText($"\r\nScene · {view.DeviceDescription}");
            }
            else if (view.Width != size.Width || view.Height != size.Height)
                view.Resize(size.Width, size.Height);

            var camera = SceneCamera;
            var sprites = SceneSprites.BuildDrawList(doc.Workspace, doc.Scene, textures, view);
            if (boundCamera is not null)
                sprites = CameraGuides.WithBars(sprites, view.WhiteTexture, camera, doc.GameSize, Pixels);
            else
            {
                if (gridVisible)
                    sprites = [.. sprites, .. GizmoOverlay.Grid(camera, Pixels, view.WhiteTexture)];
                sprites = [.. sprites, .. CameraGuides.Draw(doc, view.WhiteTexture, camera.Zoom)];
                if (doc.Selected is { Enabled: true, Sprite: not null } item)
                    sprites = [.. sprites, .. Preview.Outline(item, view.WhiteTexture, camera.Zoom),
                        .. GizmoOverlay.Draw(item, tool, drag?.Handle ?? hover, view.WhiteTexture, camera.Zoom)];
            }
            view.Render(camera, sprites);
            try { RenderCameraPreview(); }
            catch (Exception error)
            {
                DisposeCameraPreview();
                pnlCameraPreview.Visible = false;
                lblCameraPreview.Text = "Camera preview unavailable";
                output.AppendText($"\r\nCamera preview failed. {error.Message}");
                cameraPreviewFailed = true;
            }
        }
        catch (Exception ex)
        {
            previewFailed = true;
            DisposePreview();
            UpdateZoomButtons();
            previewMenu.Text = "Preview · Failed";
            lblSceneStatus.Text = "Scene preview failed. Choose another renderer in Preview to retry.";
            lblSceneStatus.Visible = true;
            output.AppendText($"\r\n{PreviewBackend} scene preview failed. {ex.Message}");
        }
    }

    private void ViewPointerButtonChanged(object? sender, ViewportPointerButtonEventArgs e)
    {
        if (e.Button is not (1 or 3) || sender != view || view is null || doc is null) return;
        if (e.IsCanceled || busy || !pnlScene.Visible || !pnlScene.Enabled)
        {
            CancelDrag();
            return;
        }

        if (e.Button == 3)
        {
            if (e.IsDown && !Navigating && CanNavigate)
            {
                pan = (CurrentView, new(e.X, e.Y));
                pnlScene.Cursor = Cursors.Hand;
            }
            else if (!e.IsDown && pan is { } gesture)
            {
                var next = gesture.Start.Pan(new Vector2(e.X, e.Y) - gesture.Press, SceneCamera.Zoom);
                pan = null;
                panPreview = null;
                ResetPointer();
                ApplyNavigation(next);
            }
            return;
        }
        if (pan is not null || boundCamera is not null) return;
        var camera = SceneCamera;
        var world = camera.ScreenToWorld(new(e.X, e.Y), view.Width, view.Height);
        if (!e.IsDown)
        {
            // The last real release can arrive after the last mouse move.
            if (drag is null) return;
            MoveGesture(world);
            drag.End(commit: true);
            drag = null;
            ResetPointer();
            btnUndo.Enabled = doc.CanUndo;
            btnRedo.Enabled = doc.CanRedo;
            RefreshPosition();
            if (pnlScene.ClientRectangle.Contains(e.X, e.Y))
                ViewPointerMoved(sender, new Vector2(e.X, e.Y));
            return;
        }

        var handle = HandleAt(world, camera.Zoom);
        var item = handle != DragHandle.None ? doc.Selected :
            CameraGuides.Pick(doc, world, camera.Zoom) ?? Preview.Pick(doc.Scene, world);
        SelectNode(item);
        if (item is null || sender != view || doc.Selected != item) return;
        if (handle == DragHandle.None && tool == SceneTool.Move) handle = DragHandle.Body;
        if (handle != DragHandle.None)
        {
            drag = new SceneDrag(doc, item, world, handle);
            pnlScene.Cursor = GizmoOverlay.CursorFor(item, handle);
            gridVisible = SnapGrid(ModifierKeys);
            RefreshPreview();
        }
    }

    private bool SnapGrid(Keys keys) => (tool is SceneTool.Move or SceneTool.Resize) && keys.HasFlag(Keys.Control);

    private DragHandle HandleAt(Vector2 world, float scale) =>
        doc?.Selected is { Enabled: true, Sprite: not null } item
            ? Gizmo.Hit(item, tool, world, scale) : DragHandle.None;

    private void ViewPointerMoved(object? sender, Vector2 pixel)
    {
        if (view == null || sender != view || busy || boundCamera != null || Navigating || doc == null) return;
        var camera = SceneCamera;
        var world = camera.ScreenToWorld(pixel, view.Width, view.Height);
        var handle = HandleAt(world, camera.Zoom);
        pnlScene.Cursor = handle != DragHandle.None && doc.Selected != null
            ? GizmoOverlay.CursorFor(doc.Selected, handle)
            : tool == SceneTool.Move && (CameraGuides.Pick(doc, world, camera.Zoom) ?? Preview.Pick(doc.Scene, world)) != null
                ? Cursors.SizeAll : Cursors.Default;
        if (hover == handle) return;
        hover = handle;
        RefreshPreview();
    }

    private void ViewPointerLeft(object? sender, EventArgs e)
    {
        if (Navigating) return;
        bool redraw = hover != DragHandle.None;
        ResetPointer();
        if (redraw) RefreshPreview();
    }

    private void ResetPointer()
    {
        hover = DragHandle.None;
        gridVisible = false;
        pnlScene.Cursor = Cursors.Default;
    }

    private bool MoveGesture(Vector2 world)
    {
        var keys = ModifierKeys;
        bool wasVisible = gridVisible;
        gridVisible = SnapGrid(keys);
        return drag!.Move(world, keys.HasFlag(Keys.Shift), keys.HasFlag(Keys.Alt), keys.HasFlag(Keys.Control)) ||
            wasVisible != gridVisible;
    }

    private void ViewPointerDragged(object? sender, Vector2 pixel)
    {
        if (doc is null || view is null || sender != view || busy) return;
        if (pan is not null) { PanTo(pixel); return; }
        if (drag is null) return;
        var camera = SceneCamera;
        if (MoveGesture(camera.ScreenToWorld(pixel, view.Width, view.Height)))
            RefreshPosition();
    }

    private void ShowCenter()
    {
        Vector2? center = doc?.Selected is { } item ? doc.Center(item) : null;
        if (LocalSpace && center.HasValue && doc?.Selected?.Parent is { } parent)
            center = parent.InverseTransformPoint(center.Value);
        ShowValue(numX, center?.X);
        ShowValue(numY, center?.Y);
    }

    private void RefreshPosition()
    {
        ShowTransform();
        if (doc?.Selected is { } item)
        {
            ShowValue(numW, item.Size.X);
            ShowValue(numH, item.Size.Y);
            if (item.BoxCollider is { Size: null })
            {
                ShowValue(numBoxX, item.Size.X);
                ShowValue(numBoxY, item.Size.Y);
            }
        }
        UpdateToolHint();
        RefreshPreview();
    }

    private void CancelDrag()
    {
        ResetPointer();
        if (pan is not null)
        {
            pan = null;
            panPreview = null;
            view?.ReleasePointerCapture();
            UpdateZoomButtons();
            RefreshPreview();
            return;
        }
        if (drag is null) return;
        drag.End(commit: false);
        drag = null;
        // Releasing capture can synchronously raise a canceled button event.
        view?.ReleasePointerCapture();
        RefreshPosition();
    }

    private void DisposePreview()
    {
        DisposeCameraPreview();
        cameraPreviewFailed = false;
        if (view is null) return;
        var previous = view;
        view = null;
        pan = null;
        panPreview = null;
        drag?.End(commit: false);
        drag = null;
        previous.PointerButtonChanged -= ViewPointerButtonChanged;
        previous.PointerDragged -= ViewPointerDragged;
        previous.PointerMoved -= ViewPointerMoved;
        previous.PointerLeft -= ViewPointerLeft;
        textures.Clear();
        try { previous.Dispose(); }
        catch (Exception error)
        {
            output.AppendText($"\r\nCould not release the {previous.Backend} preview. {error.Message}");
        }
    }
}
