using System.Numerics;
using AlpacaEngine;
using AlpacaEngine.Commands;
using AlpacaEngine.Editor;
using AlpacaEngine.Editor.Windows;
using AlpacaEngine.Editor.Windows.Viewport;
using AlpacaEngine.Editor.Windows.Viewport.Gizmo;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;
using AlpacaEngine.Extensions;
using AlpacaEngine.Managers;
using Raylib_cs;
using ImGuiNET;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

if (args.Contains("--wireframe-only"))
{
    WireframeChecks.Run();
    return;
}

if (args.Contains("--component-removal-only"))
{
    ComponentRemovalChecks.Run();
    return;
}

if (args.Contains("--materials-only"))
{
    MaterialChecks.Run();
    return;
}

if (args.Contains("--component-lifecycle-only"))
{
    ComponentLifecycleChecks.Run();
    return;
}

if (args.Contains("--particles-only"))
{
    ParticleChecks.Run();
    return;
}

if (args.Contains("--logging-only"))
{
    LoggingChecks.Run();
    return;
}

if (args.Contains("--gizmo-pivot-only"))
{
    GizmoPivotChecks.Run();
    return;
}

if (args.Contains("--hierarchy-only"))
{
    HierarchyChecks.Run();
    return;
}

if (args.Contains("--duplication-only"))
{
    DuplicationChecks.Run();
    return;
}

if (args.Contains("--lighting-only"))
{
    LightingChecks.Run();
    return;
}

if (!args.Contains("--editor-only"))
{
    ComponentRemovalChecks.Run();
    ComponentLifecycleChecks.Run();
    RunAssetBrowserChecks();
    AssetFolderChecks.Run();
}

if (args.Contains("--asset-browser-only"))
{
    Console.WriteLine("Asset browser checks passed.");
    return;
}

CommandManager.Clear();
CommandManager.Undo();
CommandManager.Redo();
Check(!CommandManager.CanUndo && !CommandManager.CanRedo, "Empty history is safe");

var edited = new GameObject();

var originalName = edited.Name;
CommandManager.Do(new ChangeValueCommand<string>(value => edited.Name = value, edited.Name, "Renamed"));
Check(edited.Name == "Renamed" && CommandManager.CanUndo, "Execute change");
EditorState.Selected = new GameObject();
CommandManager.Undo();
Check(edited.Name == originalName && CommandManager.CanRedo, "Undo targets original object");
CommandManager.Redo();
Check(edited.Name == "Renamed" && !CommandManager.CanRedo, "Redo change");
CommandManager.Undo();
CommandManager.RecordChange(value => edited.Name = value, edited.Name, edited.Name);
Check(CommandManager.CanRedo && !CommandManager.CanUndo, "No-op preserves Redo");
edited.LocalPosition = Vector3.One;
CommandManager.RecordChange(value => edited.LocalPosition = value, Vector3.Zero, edited.LocalPosition);
Check(!CommandManager.CanRedo && edited.LocalPosition == Vector3.One, "Record applied edit clears Redo");
CommandManager.Undo();
Check(edited.LocalPosition == Vector3.Zero, "Undo recorded edit");
CommandManager.Redo();
Check(edited.LocalPosition == Vector3.One, "Redo recorded edit");
EditorState.CurrentScene = new Scene { GameObjects = [new GameObject()] };
Check(!CommandManager.CanUndo && !CommandManager.CanRedo && EditorState.Selected == null, "Scene change clears history and selection");

var originalObjects = EditorState.CurrentScene.GameObjects;

var addedChild = new GameObject();

var addedObject = new GameObject { Children = [addedChild] };

var addedObjects = new List<GameObject>(originalObjects) { addedObject };
CommandManager.Do(new ChangeValueCommand<List<GameObject>>(
    objects => EditorState.CurrentScene.GameObjects = objects, originalObjects, addedObjects));
EditorState.Selected = addedObject;
EditorState.ValidateSelection();
Check(EditorState.Selected == addedObject, "Scene member stays selected");
CommandManager.Undo();
EditorState.ValidateSelection();
Check(EditorState.Selected == null && CommandManager.CanRedo, "Undo addition clears stale selection and preserves Redo");
CommandManager.Redo();
Check(EditorState.CurrentScene.GameObjects.Contains(addedObject), "Redo restores removed object");
EditorState.Selected = addedChild;
EditorState.ValidateSelection();
Check(EditorState.Selected == addedChild, "Nested scene member stays selected");
CommandManager.Undo();
EditorState.ValidateSelection();
Check(EditorState.Selected == null && CommandManager.CanRedo, "Removing parent clears selected descendant");
EditorState.Selected = originalObjects[0];
EditorState.ValidateSelection();
Check(EditorState.Selected == originalObjects[0], "Unrelated removal preserves valid selection");
CommandManager.Clear();

var sibling = new GameObject();

var descendant = new GameObject();

var nested = new GameObject { Children = [descendant] };

var originalNestedName = nested.Name;

var parent = new GameObject { Children = [nested, sibling] };
EditorState.CurrentScene = new Scene { GameObjects = [parent, new GameObject()] };
EditorState.RenameGameObject(nested, "  Nested renamed  ");
Check(nested.Name == "Nested renamed", "Hierarchy rename trims the name");
CommandManager.Undo();
Check(nested.Name == originalNestedName, "Undo hierarchy rename");
EditorState.RenameGameObject(nested, originalNestedName);
EditorState.RenameGameObject(nested, "  ");
Check(!CommandManager.CanUndo && CommandManager.CanRedo, "Unchanged and empty names preserve history");
CommandManager.Redo();
Check(nested.Name == "Nested renamed", "Redo hierarchy rename");
CommandManager.Clear();
EditorState.Selected = descendant;
EditorState.DeleteGameObject(nested);
Check(parent.Children!.SequenceEqual(new[] { sibling }) && nested.Parent == null,
    "Delete nested object from its owning list");
Check(EditorState.Selected == null && nested.Children![0] == descendant && descendant.Parent == nested,
    "Delete subtree clears descendant selection and keeps subtree intact");
CommandManager.Undo();
Check(parent.Children!.SequenceEqual(new[] { nested, sibling }) && nested.Parent == parent,
    "Undo deletion restores order and parent");
CommandManager.Redo();
Check(parent.Children!.SequenceEqual(new[] { sibling }) && nested.Parent == null,
    "Redo nested deletion");
CommandManager.Undo();
EditorState.Selected = sibling;
EditorState.DeleteGameObject(nested);
Check(EditorState.Selected == sibling, "Deleting a sibling preserves selection");
CommandManager.Undo();
EditorState.DeleteGameObject(parent);
Check(EditorState.CurrentScene.GameObjects.Count == 1 && EditorState.Selected == null,
    "Root deletion clears selected descendant");
CommandManager.Undo();
Check(EditorState.CurrentScene.GameObjects[0] == parent && parent.Children![0] == nested,
    "Undo root deletion restores subtree and order");
CommandManager.Clear();
EditorState.DeleteGameObject(new GameObject());
EditorState.RenameGameObject(new GameObject(), "Not in scene");
Check(!CommandManager.CanUndo, "Objects outside the scene do not create history");

EditorState.AddGameObject();

var emptyObject = EditorState.Selected!;
Check(emptyObject.GetType() == typeof(GameObject) && emptyObject.Components.Count == 0,
    "Add creates and selects a plain empty GameObject");
CommandManager.Undo();
EditorState.ValidateSelection();
Check(!EditorState.CurrentScene.GameObjects.Contains(emptyObject) && EditorState.Selected == null,
    "Undo empty object creation");
CommandManager.Redo();

var modelRenderer = new ModelRenderComponent();
EditorState.AddComponent(emptyObject, modelRenderer);
Check(emptyObject.Components.Single() == modelRenderer, "Add model renderer component");
emptyObject.Render();
Check(!modelRenderer.TryGetModel(out _), "An unconfigured model renderer is safe without a graphics context");
CommandManager.Undo();
Check(emptyObject.Components.Count == 0, "Undo component addition");
CommandManager.Redo();
Check(emptyObject.Components.Single() == modelRenderer, "Redo component addition preserves instance");
CommandManager.Clear();

var transformParent = new GameObject { LocalPosition = new Vector3(3, 4, 5),
    LocalRotation = new Vector3(15, 40, 10) };

var transformChild = new GameObject { LocalPosition = Vector3.UnitX,
    LocalRotation = new Vector3(25, 5, 60), Parent = transformParent };

var matrixDirection = Vector3.TransformNormal(Vector3.UnitZ, transformChild.WorldMatrix);

var quaternionDirection = Vector3.Transform(Vector3.UnitZ, transformChild.WorldRotation);
Check(Vector3.Distance(matrixDirection, quaternionDirection) < 0.0001f,
    "World quaternion agrees with hierarchical matrix rotation");

static void RunAssetBrowserChecks()
{
var assetFolder = Path.Combine(Path.GetTempPath(), "AlpacaAssetTests-" + Guid.NewGuid());
var nestedAssets = Path.Combine(assetFolder, "Models");
Directory.CreateDirectory(nestedAssets);
try
{
    var modelAsset = Path.Combine(nestedAssets, "Alpaca.GLB");
    var imageAsset = Path.Combine(nestedAssets, "Alpaca.png");
    File.WriteAllText(modelAsset, "test model");
    File.WriteAllText(imageAsset, "test image");
    File.WriteAllText(Path.Combine(nestedAssets, "Alpaca.txt"), "unsupported");
    try
    {
        Directory.CreateSymbolicLink(Path.Combine(nestedAssets, "Cycle"), assetFolder);
        File.CreateSymbolicLink(Path.Combine(nestedAssets, "Linked.glb"), modelAsset);
    }
    catch (IOException exception) when ((exception.HResult & 0xffff) == 1314)
    {
        Console.WriteLine("Skipping symbolic-link fixtures: Windows requires the symbolic-link privilege.");
    }

    Check(AssetBrowser.Search(assetFolder, "ALPACA", ModelManager.SupportedExtensions, out _)
        .SequenceEqual(new[] { modelAsset }),
        "Picker search finds nested models case-insensitively and skips other formats and links");

    Check(AssetBrowser.Search(assetFolder, "alpaca", null, out _).Length == 2,
        "Main browser searches all supported asset types");

    Check(AssetBrowser.Search(assetFolder, "models", ModelManager.SupportedExtensions, out _)
        .SequenceEqual(new[] { modelAsset }),
        "Search matches project-relative directory names");

    Check(AssetBrowser.Search(assetFolder, "missing", ModelManager.SupportedExtensions, out _).Length == 0,
        "A fresh query returns fresh results");

    Check(ModelManager.SupportedExtensions.Contains(".OBJ") && !ModelManager.SupportedExtensions.Contains(".png"),
        "Model extension filter is case-insensitive and excludes images");
}
finally
{
    if (Directory.Exists(Path.Combine(nestedAssets, "Cycle")))
        Directory.Delete(Path.Combine(nestedAssets, "Cycle"));

    foreach (var file in Directory.GetFiles(nestedAssets)) File.Delete(file);

    Directory.Delete(nestedAssets);
    Directory.Delete(assetFolder);
}
}

var sceneFolder = Path.Combine(Path.GetTempPath(), "AlpacaSceneTests-" + Guid.NewGuid());
Directory.CreateDirectory(sceneFolder);
try
{
    var scenePath = EditorState.CreateScene(sceneFolder, " Test Scene.scene ");
    Check(File.Exists(scenePath), "Create scene writes an asset");
    EditorState.OpenScene(scenePath);
    Check(EditorState.CurrentScene.Name == "Test Scene" && EditorState.CurrentScene.GameObjects.Count == 0,
        "New scene is empty and has the requested name");
    Check(EditorState.CurrentScene.BackgroundColor == Vector3.Zero, "New scene has a black background");

    var savedChild = new GameObject { Name = "Child", LocalPosition = new Vector3(1, 2, 3) };
    var savedParent = new GameObject { Name = "Parent", LocalScale = new Vector3(2, 3, 4), Children = [savedChild] };
    EditorState.CurrentScene.GameObjects.Add(savedParent);
    EditorState.CurrentScene.BackgroundColor = new Vector3(1, 1, 0);
    EditorState.SaveScene();
    EditorState.Selected = savedChild;
    EditorState.RenameGameObject(savedParent, "Unsaved rename");
    EditorState.OpenScene(scenePath);

    var loadedParent = EditorState.CurrentScene.GameObjects.Single();
    Check(EditorState.CurrentScene.BackgroundColor == new Vector3(1, 1, 0), "Scene background survives save and load");
    Check(loadedParent.GetType() == typeof(GameObject) && loadedParent.Name == "Parent" && loadedParent.Id == savedParent.Id
        && loadedParent.LocalScale == savedParent.LocalScale, "Scene round trip preserves type, identity and fields");
    Check(loadedParent.Children!.Single().Parent == loadedParent
        && loadedParent.Children[0].LocalPosition == savedChild.LocalPosition, "Scene round trip restores hierarchy and transforms");
    Check(EditorState.Selected == null && !CommandManager.CanUndo && !CommandManager.CanRedo,
        "Opening a scene clears selection and history");

    var componentObject = new GameObject { Components = [new ModelRenderComponent { ModelPath = "assets/test.glb" }] };
    EditorState.CurrentScene.GameObjects.Add(componentObject);
    EditorState.SaveScene();
    EditorState.OpenScene(scenePath);

    var loadedObject = EditorState.CurrentScene.GameObjects[1];
    Check(loadedObject.GetType() == typeof(GameObject)
        && loadedObject.Components.Single() is ModelRenderComponent { ModelPath: "assets/test.glb" },
        "Plain GameObject and component asset path survive scene round trip");
    try { EditorState.CreateScene(sceneFolder, "Test Scene"); throw new Exception("Duplicate scene accepted"); }
    catch (IOException) { }
    try { EditorState.CreateScene(sceneFolder, "../Outside"); throw new Exception("Invalid name accepted"); }
    catch (ArgumentException) { }

    var activeScene = EditorState.CurrentScene;
    var brokenPath = Path.Combine(sceneFolder, "Broken.scene");
    File.WriteAllText(brokenPath, "not json");
    try { EditorState.OpenScene(brokenPath); throw new Exception("Invalid scene accepted"); }
    catch (System.Text.Json.JsonException) { }
    Check(EditorState.CurrentScene == activeScene && EditorState.CurrentScenePath == scenePath,
        "Failed open preserves the active scene and its save path");
    EditorState.Selected = loadedObject;
    EditorState.RenameGameObject(loadedObject, "Keep selection and history");

    foreach (var invalidObject in new[]
             {
                 "{\"Components\":null}",
                 "{\"Components\":[null]}",
                 "{\"Children\":[{\"Components\":null}]}",
                 "{\"Children\":[{\"Components\":[null]}]}"
             })
    {
        File.WriteAllText(brokenPath, "{\"GameObjects\":[" + invalidObject + "]}");
        try { EditorState.OpenScene(brokenPath); throw new Exception("Invalid components accepted"); }
        catch (System.Text.Json.JsonException) { }
        Check(EditorState.CurrentScene == activeScene && EditorState.CurrentScenePath == scenePath
            && EditorState.Selected == loadedObject && CommandManager.CanUndo,
            "Invalid components preserve the active scene, save path, selection and history");
    }

    EditorState.CurrentScene.Name = "Changed display name";
    EditorState.SaveScene();
    EditorState.OpenScene(scenePath);
    Check(EditorState.CurrentScene.Name == "Changed display name", "Save updates the opened asset path");

    var sceneBeforeDelete = EditorState.CurrentScene;
    EditorState.Selected = EditorState.CurrentScene.GameObjects[0];
    EditorState.RenameGameObject(EditorState.Selected, "Before deletion");
    EditorState.DeleteAsset(Path.Combine(sceneFolder, ".", "Test Scene.scene"));
    Check(!File.Exists(scenePath) && EditorState.CurrentScene != sceneBeforeDelete
        && EditorState.CurrentScenePath == null && EditorState.CurrentScene.Name == new Scene().Name
        && EditorState.CurrentScene.GameObjects.Count == new Scene().GameObjects.Count,
        "Deleting the edited scene resets to the default scene and normalizes paths");
    Check(EditorState.Selected == null && !CommandManager.CanUndo && !CommandManager.CanRedo,
        "Deleting the edited scene clears selection and history");

    var defaultScene = EditorState.CurrentScene;
    var disposablePath = EditorState.CreateScene(sceneFolder, "Disposable");
    EditorState.DeleteAsset(disposablePath);
    Check(!File.Exists(disposablePath) && EditorState.CurrentScene == defaultScene,
        "Deleting an inactive scene preserves the current scene");

    var imagePath = Path.Combine(sceneFolder, "Image.png");
    File.WriteAllText(imagePath, "test asset");
    EditorState.DeleteAsset(imagePath);
    Check(!File.Exists(imagePath), "Delete a non-scene asset");
    try { EditorState.DeleteAsset(sceneFolder); throw new Exception("Directory deletion accepted"); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    Check(EditorState.CurrentScene == defaultScene, "Failed deletion preserves editing state");
}
finally
{
    foreach (var file in Directory.GetFiles(sceneFolder)) File.Delete(file);

    Directory.Delete(sceneFolder);
}

Check(Gizmo.IntersectPlane(new Ray(new Vector3(2, 3, 5), -Vector3.UnitZ), Vector3.Zero,
    Vector3.UnitZ, out var hit) && Vector3.Distance(hit, new Vector3(2, 3, 0)) < 0.0001f,
    "Drag plane intersection");
Check(!Gizmo.IntersectPlane(new Ray(Vector3.UnitZ, Vector3.UnitX), Vector3.Zero,
    Vector3.UnitZ, out _), "Parallel ray must not start a drag");
Check(!Gizmo.IntersectPlane(new Ray(Vector3.UnitZ, Vector3.UnitZ), Vector3.Zero,
    Vector3.UnitZ, out _), "Intersection behind ray must be rejected");
Check(MathF.Abs(Gizmo.SignedAngle(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ) - MathF.PI / 2) < 0.0001f,
    "Signed rotation angle");
Check(MathF.Abs(Gizmo.SegmentDistance(new Vector2(5, 3), Vector2.Zero, new Vector2(10, 0)) - 3) < 0.0001f,
    "Screen-space handle hit testing");

foreach (var degrees in new[] { new Vector3(20, 40, 60), new Vector3(-70, 130, -45),
             new Vector3(90, 30, 20), new Vector3(-90, 30, 20), new Vector3(120, -150, 175) })
{
    var rotation = GameObject.Orientation(degrees);
    var roundTrip = GameObject.Orientation(rotation.ToEulerAngles());
    Check(MathF.Abs(Quaternion.Dot(rotation, roundTrip)) > 0.99999f, "Euler/quaternion round trip: " + degrees);
}

Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
Raylib.InitWindow(640, 480, "Gizmo checks");
try
{
    var modelFolder = Path.Combine(Path.GetTempPath(), "AlpacaPicking-" + Guid.NewGuid());
    Directory.CreateDirectory(modelFolder);

    try
    {
        var modelPath = Path.Combine(modelFolder, "Box.obj");
        File.WriteAllText(modelPath, "v -0.5 -0.5 -0.5\nv 0.5 -0.5 -0.5\nv 0.5 0.5 -0.5\nv -0.5 0.5 -0.5\nv -0.5 -0.5 0.5\nv 0.5 -0.5 0.5\nv 0.5 0.5 0.5\nv -0.5 0.5 0.5\nf 1 2 3\nf 1 3 4\nf 5 7 6\nf 5 8 7\n");

        var modelObject = new GameObject
        {
            LocalPosition = new Vector3(2, 1, 0), LocalScale = new Vector3(2, 4, 6),
            LocalRotation = new Vector3(0, 90, 0),
            Components = [new ModelRenderComponent { ModelPath = modelPath }]
        };
        EditorState.CurrentScene = new Scene { GameObjects = [modelObject, new GameObject()] };
        Check(Picking.PickAtMouse(new Ray(new Vector3(2, 1, 10), -Vector3.UnitZ)) == modelObject,
            "Picking a rotated and scaled model component");
        Check(Picking.PickAtMouse(new Ray(new Vector3(2, 1, 10), Vector3.UnitZ)) == null,
            "Picking behind camera");
        Check(Picking.PickAtMouse(new Ray(new Vector3(20, 1, 10), -Vector3.UnitZ)) == null,
            "Picking misses objects without geometry");
    }
    finally
    {
        ModelManager.UnloadAll();

        foreach (var file in Directory.GetFiles(modelFolder)) File.Delete(file);

        Directory.Delete(modelFolder);
    }

    Rlgl.MatrixMode(MatrixMode.ModelView);
    transformParent.LocalScale = new Vector3(2, 3, 4);
    transformChild.PushTransform();

    var nativeMatrix = Rlgl.GetMatrixTransform();
    transformChild.PopTransform();

    var nativePoint = Raymath.Vector3Transform(Vector3.One, nativeMatrix);
    var expectedPoint = Vector3.Transform(Vector3.One, transformChild.WorldMatrix);
    Check(Vector3.Distance(nativePoint, expectedPoint) < 0.0001f,
        "OpenGL matrix matches System.Numerics including translation and parent shear");

    foreach (var projection in new[] { CameraProjection.Perspective, CameraProjection.Orthographic })
    {
        var camera = new Camera3D { Position = new Vector3(0, 0, 10), Target = Vector3.Zero,
            Up = Vector3.UnitY, FovY = projection == CameraProjection.Perspective ? 60 : 10, Projection = projection };

        foreach (var size in new[] { new Vector2(800, 600), new Vector2(400, 300) })
        {
            var world = new Vector3(1, 2, 0);
            var pixel = Raylib.GetWorldToScreenEx(world, camera, (int)size.X, (int)size.Y);
            var ray = Raylib.GetScreenToWorldRayEx(pixel, camera, (int)size.X, (int)size.Y);
            Check(Gizmo.IntersectPlane(ray, Vector3.Zero, Vector3.UnitZ, out hit)
                && Vector3.Distance(hit, world) < 0.001f, "Projection/ray round trip: " + projection);
        }
    }

    var context = ImGui.CreateContext();
    try
    {
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(640, 480);
        io.DeltaTime = 1f / 60;
        unsafe { io.NativePtr->IniFilename = null; }
        io.Fonts.GetTexDataAsRGBA32(out IntPtr pixels, out int width, out int height);

        var deleteChild = new GameObject();
        var deleteTarget = new GameObject { Children = [deleteChild] };
        EditorState.CurrentScene = new Scene { GameObjects = [deleteTarget] };
        EditorState.Selected = deleteTarget;

        void DeleteFrame(bool pressed, bool focusViewport = true, bool textInput = false, bool popup = false)
        {
            io.AddKeyEvent(ImGuiKey.Delete, pressed);
            ImGui.NewFrame();
            ImGui.Begin("Other panel");

            if (!focusViewport) ImGui.SetWindowFocus();

            ImGui.End();
            ImGui.Begin("3D Viewport");

            if (focusViewport) ImGui.SetWindowFocus();

            if (popup) ImGui.OpenPopup("Delete blocker");

            // Simulate the backend text-input request independently of window focus.
            io.WantTextInput = textInput;
            Viewport.HandleDelete();

            if (ImGui.BeginPopup("Delete blocker"))
            {
                ImGui.CloseCurrentPopup();
                ImGui.EndPopup();
            }

            ImGui.End();
            ImGui.Render();
        }

        DeleteFrame(false);
        DeleteFrame(true, focusViewport: false);
        Check(EditorState.CurrentScene.GameObjects.Contains(deleteTarget) && !CommandManager.CanUndo,
            "Delete in another panel preserves the viewport selection");
        DeleteFrame(false);
        DeleteFrame(true, textInput: true);
        Check(EditorState.CurrentScene.GameObjects.Contains(deleteTarget), "Text input blocks viewport deletion");
        DeleteFrame(false);
        DeleteFrame(true, popup: true);
        Check(EditorState.CurrentScene.GameObjects.Contains(deleteTarget), "A popup blocks viewport deletion");
        DeleteFrame(false);
        DeleteFrame(true);
        Check(EditorState.CurrentScene.GameObjects.Count == 0 && EditorState.Selected == null,
            "Viewport Delete removes selection and subtree");
        CommandManager.Undo();
        Check(EditorState.CurrentScene.GameObjects.Single() == deleteTarget && deleteTarget.Children![0] == deleteChild,
            "Undo viewport Delete restores the subtree");
        EditorState.Selected = deleteTarget;
        DeleteFrame(true);
        Check(EditorState.CurrentScene.GameObjects.Contains(deleteTarget), "Holding Delete does not repeat deletion");
        CommandManager.Redo();
        Check(EditorState.CurrentScene.GameObjects.Count == 0, "Redo viewport Delete");
        DeleteFrame(false);
        DeleteFrame(true);
        Check(!CommandManager.CanRedo, "Delete without a selection is safe");
        DeleteFrame(false);
        CommandManager.Clear();

        var inspectorTarget = new GameObject();
        var originalInspectorName = inspectorTarget.Name;
        EditorState.Selected = inspectorTarget;

        void InspectorFrame(Vector2 mouse, bool down, string text = null)
        {
            io.AddMousePosEvent(mouse.X, mouse.Y);
            io.AddMouseButtonEvent(0, down);

            if (text != null) io.AddInputCharactersUTF8(text);

            ImGui.NewFrame();
            ImGui.SetNextWindowPos(Vector2.Zero);
            ImGui.SetNextWindowSize(io.DisplaySize);
            Inspector.Render();
            ImGui.Render();
        }

        InspectorFrame(Vector2.Zero, false);

        var fieldY = ImGui.GetFrameHeight() + ImGui.GetStyle().WindowPadding.Y + ImGui.GetFrameHeight() / 2;
        var nameMouse = new Vector2(80, fieldY);
        InspectorFrame(nameMouse, true);
        InspectorFrame(nameMouse, false);
        InspectorFrame(nameMouse, false, "test");
        Check(inspectorTarget.Name != originalInspectorName && !CommandManager.CanUndo,
            "Inspector text preview stays out of history");

        var renamed = inspectorTarget.Name;
        var emptyMouse = new Vector2(500, 300);
        InspectorFrame(emptyMouse, true);
        InspectorFrame(emptyMouse, false);
        Check(CommandManager.CanUndo, "Leaving Inspector field records edit");
        CommandManager.Undo();
        Check(inspectorTarget.Name == originalInspectorName && !CommandManager.CanUndo, "Inspector name is one Undo");
        CommandManager.Redo();
        Check(inspectorTarget.Name == renamed, "Redo Inspector name");
        CommandManager.Clear();

        var positionMouse = nameMouse + new Vector2(0, ImGui.GetFrameHeightWithSpacing());
        InspectorFrame(positionMouse, true);
        InspectorFrame(positionMouse + new Vector2(20, 0), true);
        InspectorFrame(positionMouse + new Vector2(40, 0), true);
        Check(inspectorTarget.LocalPosition != Vector3.Zero && !CommandManager.CanUndo,
            "Inspector position previews while dragging");
        InspectorFrame(positionMouse + new Vector2(40, 0), false);

        var inspectorPosition = inspectorTarget.LocalPosition;
        CommandManager.Undo();
        Check(inspectorTarget.LocalPosition == Vector3.Zero && !CommandManager.CanUndo,
            "Inspector drag is one Undo");
        CommandManager.Redo();
        Check(inspectorTarget.LocalPosition == inspectorPosition, "Redo Inspector drag");
        CommandManager.Clear();

        var inspectorSun = new GameObject { Components = [new SunLightSourceComponent()] };
        var inspectorLight = (SunLightSourceComponent)inspectorSun.Components[0];
        EditorState.Selected = inspectorSun;
        InspectorFrame(Vector2.Zero, false);

        var intensityMouse = nameMouse + new Vector2(0, 6 * ImGui.GetFrameHeightWithSpacing());
        InspectorFrame(intensityMouse, true);
        InspectorFrame(intensityMouse + new Vector2(40, 0), true);
        Check(inspectorLight.Intensity != 1f && !CommandManager.CanUndo,
            "Sun intensity previews while dragging in the Inspector");
        InspectorFrame(intensityMouse + new Vector2(40, 0), false);

        var editedIntensity = inspectorLight.Intensity;
        CommandManager.Undo();
        Check(inspectorLight.Intensity == 1f && !CommandManager.CanUndo,
            "Sun intensity drag is one Undo");
        CommandManager.Redo();
        Check(inspectorLight.Intensity == editedIntensity, "Redo sun intensity edit");
        CommandManager.Clear();

        var camera = new Camera3D { Position = new Vector3(0, 0, 10), Target = Vector3.Zero,
            Up = Vector3.UnitY, FovY = 60, Projection = CameraProjection.Perspective };
        var target = new GameObject();
        EditorState.ViewTexture = new RenderTexture2D { Texture = new Texture2D { Width = 640, Height = 480 } };
        Gizmo.Mode = Gizmo.Operation.Move;
        Gizmo.Local = false;
        Gizmo.Pivot = Gizmo.PivotPoint.ActiveObject;

        bool Frame(Vector2 mouse, bool down)
        {
            io.AddMousePosEvent(mouse.X, mouse.Y);
            io.AddMouseButtonEvent(0, down);
            ImGui.NewFrame();
            ImGui.SetNextWindowPos(Vector2.Zero);
            ImGui.SetNextWindowSize(io.DisplaySize);
            ImGui.Begin("Gizmo test", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize);

            var consumed = Gizmo.Draw(target, camera, Vector2.Zero, io.DisplaySize, true);
            ImGui.End();
            ImGui.Render();
            Check(ImGui.GetDrawData().TotalVtxCount > 0, "Gizmo overlay emits draw commands");
            return consumed;
        }

        Frame(new Vector2(390, 240), false);
        Check(Frame(new Vector2(390, 240), true) && Gizmo.IsDragging, "Axis click captures drag");
        Check(Frame(new Vector2(410, 240), true) && target.LocalPosition.X > 0.4f
            && MathF.Abs(target.LocalPosition.Y) < 0.0001f, "Drag moves only selected axis");
        Check(!CommandManager.CanUndo, "Drag preview does not enter history");
        Check(Frame(new Vector2(410, 240), false) && !Gizmo.IsDragging, "Release ends drag and consumes click");

        var moved = target.LocalPosition;
        CommandManager.Undo();
        Check(target.LocalPosition == Vector3.Zero && !CommandManager.CanUndo, "Whole drag is one Undo");
        CommandManager.Redo();
        Check(target.LocalPosition == moved, "Redo restores drag result");
        CommandManager.Clear();
        target.LocalPosition = Vector3.Zero;

        var groupParent = new GameObject { LocalRotation = new Vector3(0, 0, 90) };
        var groupChild = new GameObject { LocalPosition = Vector3.UnitX, Parent = groupParent };
        var groupMember = new GameObject { LocalPosition = Vector3.UnitY, Parent = groupParent };
        EditorState.CurrentScene = new Scene { GameObjects = [target, groupParent] };
        groupParent.Children = [groupChild, groupMember];
        EditorState.Select(groupParent);
        EditorState.Select(groupChild, true);
        EditorState.Select(target, true);

        var originalParent = groupParent.WorldPosition;
        var originalChild = groupChild.WorldPosition;
        var originalMember = groupMember.WorldPosition;
        Frame(new Vector2(390, 240), false);
        Frame(new Vector2(390, 240), true);
        Frame(new Vector2(410, 240), true);
        Frame(new Vector2(410, 240), false);

        var groupOffset = target.WorldPosition;
        Check(groupOffset.X > 0.4f && Vector3.Distance(groupParent.WorldPosition, originalParent + groupOffset) < 0.0001f
            && Vector3.Distance(groupChild.WorldPosition, originalChild + groupOffset) < 0.0001f
            && Vector3.Distance(groupMember.WorldPosition, originalMember + groupOffset) < 0.0001f,
            "Group move applies one world offset without moving selected descendants twice");
        CommandManager.Undo();
        Check(target.LocalPosition == Vector3.Zero && groupParent.WorldPosition == originalParent
            && groupChild.LocalPosition == Vector3.UnitX, "One Undo restores group move");
        CommandManager.Redo();
        Check(Vector3.Distance(groupChild.WorldPosition, originalChild + groupOffset) < 0.0001f,
            "Redo restores group move");
        CommandManager.Clear();
        EditorState.Selected = target;
        target.LocalPosition = Vector3.Zero;
        Gizmo.Mode = Gizmo.Operation.Scale;
        Frame(new Vector2(390, 240), false);
        Check(Frame(new Vector2(390, 240), true) && Gizmo.IsDragging, "Scale handle captures drag");
        Frame(new Vector2(410, 240), true);
        Check(target.LocalScale.X > 1.1f && target.LocalScale.Y == 1 && target.LocalScale.Z == 1, "Scale only selected local component");
        Frame(new Vector2(410, 240), false);

        var scaled = target.LocalScale;
        CommandManager.Undo();
        Check(target.LocalScale == Vector3.One, "Undo scale drag");
        CommandManager.Redo();
        Check(target.LocalScale == scaled, "Redo scale drag");
        CommandManager.Clear();
        Gizmo.Mode = Gizmo.Operation.Rotate;
        Frame(new Vector2(380, 180), false);
        Check(Frame(new Vector2(380, 180), true) && Gizmo.IsDragging, "Rotation ring captures drag");
        Frame(new Vector2(260, 180), true);
        Check(MathF.Abs(target.LocalRotation.Z - 90) < 0.01f, "Ring drag rotates around selected axis");
        Gizmo.Cancel(true);
        Check(target.LocalRotation == Vector3.Zero && !Gizmo.IsDragging && !CommandManager.CanUndo,
            "Cancel restores starting transform without history");
        Frame(new Vector2(260, 180), false);
        Frame(new Vector2(380, 180), false);
        Frame(new Vector2(380, 180), true);
        Frame(new Vector2(260, 180), true);
        Frame(new Vector2(260, 180), false);

        var rotated = target.LocalRotation;
        CommandManager.Undo();
        Check(target.LocalRotation == Vector3.Zero, "Undo rotation drag");
        CommandManager.Redo();
        Check(target.LocalRotation == rotated, "Redo rotation drag");
        CommandManager.Clear();
        Frame(new Vector2(380, 180), false);
        Frame(new Vector2(380, 180), true);
        Frame(new Vector2(380, 180), false);
        Check(!CommandManager.CanUndo, "Click without movement does not enter history");

        var leftTarget = new GameObject { LocalPosition = new Vector3(-2, 0, 0) };
        target.LocalPosition = new Vector3(2, 0, 0);
        target.LocalRotation = Vector3.Zero;
        target.LocalScale = Vector3.One;
        EditorState.CurrentScene = new Scene { GameObjects = [leftTarget, target] };
        EditorState.Select(leftTarget);
        EditorState.Select(target, true);
        Gizmo.Pivot = Gizmo.PivotPoint.SelectionCenter;
        Gizmo.Mode = Gizmo.Operation.Rotate;
        Frame(new Vector2(380, 180), false);
        Check(Frame(new Vector2(380, 180), true) && Gizmo.IsDragging, "Group ring is picked at the selection center");
        Frame(new Vector2(260, 180), true);
        Frame(new Vector2(260, 180), false);
        Check(Vector3.Distance(leftTarget.WorldPosition, new Vector3(0, -2, 0)) < 0.001f
            && Vector3.Distance(target.WorldPosition, new Vector3(0, 2, 0)) < 0.001f,
            "Mouse drag rotates both objects around the selection center");
        CommandManager.Undo();
        Check(target.LocalPosition == new Vector3(2, 0, 0) && leftTarget.LocalRotation == Vector3.Zero,
            "Group mouse rotation is one Undo");
        CommandManager.Clear();

        Gizmo.Mode = Gizmo.Operation.Scale;
        Frame(new Vector2(390, 240), false);
        Check(Frame(new Vector2(390, 240), true) && Gizmo.IsDragging, "Group scale handle is picked at the selection center");
        Frame(new Vector2(410, 240), true);
        Check(target.LocalScale.X > 1.1f && leftTarget.LocalScale.X > 1.1f
            && target.WorldPosition.X > 2.2f && leftTarget.WorldPosition.X < -2.2f,
            "Mouse scale changes both sizes and spacing");
        io.AddKeyEvent(ImGuiKey.Escape, true);
        Frame(new Vector2(410, 240), true);
        Check(!Gizmo.IsDragging && target.LocalScale == Vector3.One && leftTarget.LocalScale == Vector3.One
            && target.LocalPosition == new Vector3(2, 0, 0) && !CommandManager.CanUndo,
            "Escape restores the entire group without history");
        io.AddKeyEvent(ImGuiKey.Escape, false);
        Frame(new Vector2(410, 240), false);
    }
    finally { Gizmo.Cancel(); ImGui.DestroyContext(context); }
}
finally { Raylib.CloseWindow(); }
Console.WriteLine("Command history, Inspector and Gizmo checks passed.");
LightingChecks.Run();
HierarchyChecks.Run();
DuplicationChecks.Run();
GizmoPivotChecks.Run();
ParticleChecks.Run();

MaterialChecks.Run();
WireframeChecks.Run();
