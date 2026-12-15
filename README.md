# AlpacaEngine

AlpacaEngine is an educational 3D engine and scene editor built in C#. It is a hobby project that I intend to evolve into a foundation for a small-scale game, inspired by the aesthetic and feel of the mid-PlayStation 2 to early-PlayStation 3 era. The project is currently under development.

## Current Features

- An object hierarchy that supports drag-and-drop, multi-selection, and duplication. Object and component properties can be edited via the **Inspector**.
- A 3D viewport equipped with translation, rotation, and scaling tools. You can toggle between coordinate systems and adjust the pivot point for transformations.
- An asset browser and the ability to save scenes as `.scene` files.
- Support for loading 3D models, configuring material colors and textures, directional lighting, and particle systems.

## Getting Started

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and run the following command from the repository root:

```sh
dotnet run --project AlpacaEngine.csproj
```

By default, the **Assets** panel displays the current directory. To keep your scenes and models separate from the engine source code, you can specify the path to an existing project folder. Example for Windows:

```powershell
dotnet run --project AlpacaEngine.csproj -- --proj "C:\Projects\MyGame"
```

## Creating Your First Scene

1. Right-click in an empty space within the **Assets** panel and select **New Scene**. Double-click the `.scene` file to open it.
2. In the **Hierarchy** panel, right-click in an empty space and select **Add Particle**. Select the newly added object to view its particle settings in the **Inspector**.
3. In the 3D viewport, press `W`, `E`, or `R` to switch between translation, rotation, and scaling tools. Drag the colored axis of the selected object. Hold the right mouse button while in the viewport to control the camera.
4. Save your changes via **Scene → Save Scene**. The **Edit → Undo** and **Edit → Redo** commands allow you to undo or redo actions, such as moving an object.

## Tests

The test project can be run as a console application from the repository root:

```sh
dotnet run --project AlpacaEngine.Tests/AlpacaEngine.Tests.csproj
```

## Technologies

Rendering is handled by raylib via Raylib-cs. The editor interface is built using Dear ImGui, via ImGui.NET and rlImgui-cs.
