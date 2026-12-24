using System.Numerics;
using Engine2D.Core;

namespace Workshop;

public partial class MainForm : Form
{
    private EditorSession? doc;

    public MainForm()
    {
        InitializeComponent();
        WorkshopTheme.Apply(this);
        UpdateToolBar();
        cmbSpace.SelectedIndex = 0;
        treeEntities.ImageList = HierarchyIcons();
        cameraHelp.SetToolTip(txtNewId, "Optional ID for Add or Copy. Leave blank for a generated ID.");
        cameraHelp.SetToolTip(chkActive, "To replace the active camera, activate another camera first.");
        cameraHelp.SetToolTip(btnAsset, "Reuse an image in Assets. Apply to assign it.");
        cameraHelp.SetToolTip(btnImport, "Immediately copy a new file into Assets and assign it to the current sprite.");
        cameraHelp.SetToolTip(chkBody, "Uncheck and Apply to remove the body and its collider.");
        cameraHelp.SetToolTip(chkCamera, "Uncheck and Apply to remove the camera.");
        cameraHelp.SetToolTip(chkSprite, "Uncheck and Apply to remove the sprite.");
    }

    private async void btnValidate_Click(object? sender, EventArgs e)
    {
        await RunProjectCommandAsync(export: false);
    }

    private async void btnBuild_Click(object? sender, EventArgs e) => await RunProjectCommandAsync(export: true);
    private void btnRefreshScripts_Click(object? sender, EventArgs e)
    {
        if (doc != null) scriptMetadata.Invalidate(doc.Workspace.RootDirectory);
        RefreshScripts();
    }
    private void cmbScript_SelectedIndexChanged(object? sender, EventArgs e) => UpdateScriptButtons();
    private void btnAttachScript_Click(object? sender, EventArgs e)
    {
        if (cmbScript.SelectedItem is ScriptEntry entry) ChangeScript(entry);
    }
    private void btnRemoveScript_Click(object? sender, EventArgs e) => ChangeScript(null);
    private async void btnEditScript_Click(object? sender, EventArgs e) => await OpenSourceAsync(BoundScript?.RelativePath);
    private async void btnCreateScript_Click(object? sender, EventArgs e) => await CreateScriptAsync();

    private async void listScripts_MouseDoubleClick(object? sender, MouseEventArgs e)
    {
        int index = listScripts.IndexFromPoint(e.Location);
        if (index >= 0) await OpenSourceAsync((string)listScripts.Items[index]);
    }

    private async void listScripts_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        await OpenSourceAsync(listScripts.SelectedItem as string);
    }

    private async void output_MouseDoubleClick(object? sender, MouseEventArgs e)
    {
        if (doc is null || busy) return;
        string log = output.Text;
        if (log.Length == 0) return;
        int index = output.GetCharIndexFromPosition(e.Location);
        int start = log.LastIndexOf('\n', index) + 1;
        int end = log.IndexOf('\n', start);
        string message = log[start..(end < 0 ? log.Length : end)];
        if (VisualStudioLauncher.TryParseDiagnostic(doc.Workspace.RootDirectory, message, out var path, out int line, out int column))
            await OpenSourceAsync(path, line, column);
    }

    private void btnApply_Click(object? sender, EventArgs e) => Change(Apply);
    private void btnGravity_Click(object? sender, EventArgs e) => Change(session =>
        session.SetGravity(new Vector2((float)numGravityX.Value, (float)numGravityY.Value)));
    private void btnAdd_Click(object? sender, EventArgs e) => Change(session =>
    {
        session.Add(copy: false, id: txtNewId.Text);
        txtNewId.Clear();
        tabsInspector.SelectedTab = tabTransform;
    });

    private void btnCopyId_Click(object? sender, EventArgs e) => TryEdit(() => Clipboard.SetText(txtId.Text));
    private void Component_CheckedChanged(object? sender, EventArgs e) => UpdateComponentFields();
    private void tabsInspector_SelectedIndexChanged(object? sender, EventArgs e) => RefreshPreview();

    private void cmbAddComponent_SelectionChangeCommitted(object? sender, EventArgs e)
    {
        string? component = cmbAddComponent.SelectedItem as string;
        switch (component)
        {
            case "Sprite":
                chkSprite.Checked = true;
                tabsInspector.SelectedTab = tabSprite;
                break;
            case "Rigidbody":
                chkBody.Checked = true;
                tabsInspector.SelectedTab = tabPhysics;
                break;
            case "Box collider":
            case "Circle collider":
                chkBody.Checked = true;
                cmbShape.SelectedIndex = component == "Box collider" ? 1 : 2;
                tabsInspector.SelectedTab = tabPhysics;
                break;
            case "Camera":
                chkCamera.Checked = true;
                tabsInspector.SelectedTab = tabCamera;
                break;
        }
        cmbAddComponent.SelectedIndex = 0;
    }

    private void btnClearAsset_Click(object? sender, EventArgs e) => txtAsset.Clear();

    private void btnAsset_Click(object? sender, EventArgs e) => Assets_Click(sender, e);
    private void btnCopy_Click(object? sender, EventArgs e)
    {
        if (!ReadyForInspector()) return;
        Change(session =>
        {
            session.Add(copy: true, id: txtNewId.Text);
            txtNewId.Clear();
        });
    }
    private void btnDelete_Click(object? sender, EventArgs e) => Change(session => session.Delete());
    private void btnUndo_Click(object? sender, EventArgs e) => Change(session => session.History(forward: false));
    private void btnRedo_Click(object? sender, EventArgs e) => Change(session => session.History(forward: true));
    private void btnMinus_Click(object? sender, EventArgs e) => SetZoom(ZoomStep(zoomIn: false));
    private void btnZoom_Click(object? sender, EventArgs e) => FrameScene(selected: false);
    private void btnPlus_Click(object? sender, EventArgs e) => SetZoom(ZoomStep(zoomIn: true));
    private void cmbView_SelectionChangeCommitted(object? sender, EventArgs e) => BindCamera();
    private void chkLockCamera_CheckedChanged(object? sender, EventArgs e) => UpdateZoomButtons();
    private void btnAlignCamera_Click(object? sender, EventArgs e) => AlignCamera();
    private void btnSelect_Click(object? sender, EventArgs e) => SetTool(SceneTool.Select);
    private void btnMove_Click(object? sender, EventArgs e) => SetTool(SceneTool.Move);
    private void btnRotate_Click(object? sender, EventArgs e) => SetTool(SceneTool.Rotate);
    private void btnResize_Click(object? sender, EventArgs e) => SetTool(SceneTool.Resize);
    private void toolButton_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not Button button) return;
        var icon = button == btnSelect ? SceneTool.Select : button == btnMove ? SceneTool.Move :
            button == btnRotate ? SceneTool.Rotate : SceneTool.Resize;
        ToolIcon.Draw(e.Graphics, button.ClientSize, icon, button.Enabled ? button.ForeColor : SystemColors.GrayText);
    }
    private async void btnPlay_Click(object? sender, EventArgs e) => await PlayAsync(currentScene: true);
    private async void btnPlayProject_Click(object? sender, EventArgs e) => await PlayAsync(currentScene: false);
    private void btnStop_Click(object? sender, EventArgs e) => StopGame();
    private void btnPause_Click(object? sender, EventArgs e) => SendPlayback(paused ? "resume" : "pause");
    private void btnStep_Click(object? sender, EventArgs e) => SendPlayback("step");
    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        CancelDrag();
        CheckClosing(e);
    }
    private void MainForm_Deactivate(object? sender, EventArgs e) => CancelDrag();
    private void pnlScene_LostFocus(object? sender, EventArgs e) => CancelDrag();
    private void MainForm_FormClosed(object? sender, FormClosedEventArgs e) => DisposePreview();
    private void pnlScene_HandleCreated(object? sender, EventArgs e) => RefreshPreview();
    private void pnlScene_HandleDestroyed(object? sender, EventArgs e) => DisposePreview();
    private void pnlCameraPreview_HandleDestroyed(object? sender, EventArgs e) => DisposeCameraPreview();
    private void pnlCameraPreview_Resize(object? sender, EventArgs e) => RefreshPreview();
    private void pnlScene_Resize(object? sender, EventArgs e) => UpdateViewport();
    private void pnlScene_MouseWheel(object? sender, MouseEventArgs e) => ZoomAtPointer(e);
    private void pnlScene_VisibleChanged(object? sender, EventArgs e) => UpdateViewport();
    private void treeEntities_AfterSelect(object? sender, TreeViewEventArgs e)
    {
        if (!bindingTree) SelectItem();
    }

    private void treeEntities_ItemDrag(object? sender, ItemDragEventArgs e)
    {
        if (busy || e.Button != MouseButtons.Left || e.Item is not TreeNode { Tag: Entity2D } node) return;
        treeEntities.SelectedNode = node;
        treeEntities.DoDragDrop(node, DragDropEffects.Move);
    }

    private void treeEntities_DragOver(object? sender, DragEventArgs e) =>
        e.Effect = DropTarget(e) != null ? DragDropEffects.Move : DragDropEffects.None;

    private void treeEntities_DragDrop(object? sender, DragEventArgs e)
    {
        if (DropTarget(e) is { } target) SetParent(target.Tag as Entity2D);
    }

    private void cmbParent_SelectionChangeCommitted(object? sender, EventArgs e)
    {
        if (cmbParent.SelectedItem is ParentChoice choice) SetParent(choice.Item);
    }

    private void cmbSpace_SelectionChangeCommitted(object? sender, EventArgs e) => ShowTransform();

    private void btnSave_Click(object? sender, EventArgs e)
    {
        if (busy || doc is null) return;
        if (HasPendingEdits(doc))
        {
            var apply = doc.Selected is null ? btnGravity : btnApply;
            output.Text = $"Unapplied changes. Click {apply.Text}, then save again.";
            apply.Focus();
            return;
        }
        TryEdit(() =>
        {
            doc.Save();
            output.Text = $"Saved {doc.CurrentScenePath}";
        });
    }

    private void btnOpen_Click(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select a game folder containing project.engine2d.json",
            UseDescriptionForTitle = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        OpenProject(dialog.SelectedPath);
    }

    private void btnImport_Click(object? sender, EventArgs e)
    {
        if (busy || doc?.Selected?.Sprite is null) return;
        using var file = new OpenFileDialog { Filter = "PNG images (*.png)|*.png" };
        if (file.ShowDialog(this) != DialogResult.OK) return;

        TryEdit(() => ImportTexture(file.FileName));
    }

    private void ImportTexture(string path)
    {
        if (doc?.Selected?.Sprite is not { } sprite) throw new InvalidOperationException("Select a sprite to import an image.");
        var texture = doc.ImportPng(path);
        txtAsset.Text = sprite.AssetPath;
        btnUndo.Enabled = doc.CanUndo;
        btnRedo.Enabled = doc.CanRedo;
        output.Text = $"Imported {Path.GetFileName(path)} into {sprite.AssetPath}";
        if (view != null) textures.Add(sprite.AssetPath, view.CreateTexture(texture));
        RefreshPreview();
    }

    private void OpenDocument(EditorSession next)
    {
        DisposePreview();
        doc = next;
        btnGroups.Enabled = true;
        projectMenu.Enabled = createMenu.Enabled = previewMenu.Enabled = assetsMenu.Enabled = true;
        txtNewId.Clear();
        boundCamera = null;
        chkLockCamera.Checked = false;
        freeView = SceneView.Fit(next.Scene.Size);
        previewFailed = false;
        output.Text = $"Opened {next.CurrentScenePath}\r\n{next.Scene.Entities.Count} entities";
        RefreshScripts();
        tabsInspector.SelectedTab = tabTransform;
        BindTree(opening: true);
    }

    private void SelectCurrentScene()
    {
        if (doc is null) return;
        cmbScene.SelectedIndex = doc.Workspace.Settings.Scenes.FindIndex(entry =>
            string.Equals(entry.Id, doc.CurrentSceneId, StringComparison.OrdinalIgnoreCase));
    }

    private void cmbScene_SelectionChangeCommitted(object? sender, EventArgs e)
    {
        if (busy || doc is null || cmbScene.SelectedIndex < 0) return;
        string id = doc.Workspace.Settings.Scenes[cmbScene.SelectedIndex].Id;
        if (string.Equals(doc.CurrentSceneId, id, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            if (CanSwitch()) OpenDocument(doc.OpenScene(id));
        }
        catch (Exception error)
        {
            output.Text = $"Cannot open {id}\r\n{error.Message}";
        }
        finally
        {
            SelectCurrentScene();
        }
    }

    private void SelectItem()
    {
        if (doc is null) return;

        CancelDrag();
        doc.SelectedId = (treeEntities.SelectedNode?.Tag as Entity2D)?.Id;
        var item = doc.Selected;
        gravityPanel.Visible = item == null;
        tabsInspector.Visible = btnApply.Visible = item != null;
        ShowValue(numGravityX, doc.Scene.Physics.Gravity.X);
        ShowValue(numGravityY, doc.Scene.Physics.Gravity.Y);
        ShowParents(item);

        txtName.ReadOnly = item == null;
        numX.Enabled = item != null;
        numY.Enabled = item != null;
        numW.Enabled = item != null;
        numH.Enabled = item != null;
        btnApply.Enabled = item != null && !busy;
        txtNewId.Enabled = btnAdd.Enabled = !busy;
        btnCopy.Enabled = btnDelete.Enabled = item != null && !busy;
        btnUndo.Enabled = doc.CanUndo && !busy;
        btnRedo.Enabled = doc.CanRedo && !busy;
        txtName.Text = item?.Name ?? "";
        ShowTransform();
        ShowValue(numW, item?.Size.X);
        ShowValue(numH, item?.Size.Y);
        ShowComponents(item);
        ShowScriptBinding();
        UpdateZoomButtons();
        RefreshPreview();
    }

    private static void ShowValue(NumericUpDown box, float? value)
    {
        if (value is null)
        {
            box.Text = "";
            return;
        }
        box.Value = DisplayValue(box, value.Value);
        box.Text = box.Value.ToString($"F{box.DecimalPlaces}");
    }

    // Applying another component must preserve a transform more precise than its display.
    private static decimal DisplayValue(NumericUpDown box, float value) =>
        (decimal)Math.Clamp(value, (float)box.Minimum, (float)box.Maximum);

    private static float ReadValue(NumericUpDown box, float original) =>
        DisplayValue(box, original) == box.Value ? original : (float)box.Value;

    private void TryEdit(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            output.Text = ex.Message;
        }
    }

    private void Change(Action<EditorSession> action)
    {
        if (doc is null || busy) return;
        TryEdit(() =>
        {
            var oldSize = doc.Scene.Size;
            action(doc);
            if (oldSize != doc.Scene.Size) freeView = SceneView.Fit(doc.Scene.Size);
            BindTree();
        });
    }

    private bool CanDiscard()
    {
        if (doc?.Dirty != true) return true;
        return MessageBox.Show(this, "Discard unsaved changes to the current scene?",
            "Unsaved changes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }
}
