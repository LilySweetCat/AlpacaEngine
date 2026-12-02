using System.Numerics;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;
using Raylib_cs;

namespace AlpacaEngine.Rendering;

public static class ParticleRenderer
{
    private static Mesh _mesh;
    private static Material _material;
    private static Shader _shader;
    private static bool _initialized;
    private static int _rightLocation;
    private static int _upLocation;
    private static Matrix4x4[] _instances = [];
    private static readonly List<(Vector3 Position, float Size, Vector4 Color, float Depth)> Visible = [];

    public static unsafe void Initialize()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "assets", "shaders");
        _shader = Raylib.LoadShader(Path.Combine(directory, "particles.vert"), Path.Combine(directory, "particles.frag"));
        var instanceLocation = Raylib.GetShaderLocationAttrib(_shader, "instanceTransform");

        if (!Raylib.IsShaderValid(_shader) || instanceLocation < 0)
        {
            Raylib.UnloadShader(_shader);
            throw new InvalidOperationException("Could not load the particle instancing shader.");
        }

        _shader.Locs[(int)ShaderLocationIndex.MatrixModel] = instanceLocation;
        _rightLocation = Raylib.GetShaderLocation(_shader, "cameraRight");
        _upLocation = Raylib.GetShaderLocation(_shader, "cameraUp");
        _mesh = Raylib.GenMeshPlane(1, 1, 1, 1);
        _material = Raylib.LoadMaterialDefault();
        _material.Shader = _shader;
        _initialized = true;
    }

    public static void Draw(Scene scene, Camera3D camera)
    {
        if (!_initialized) return;

        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
        var up = Vector3.Normalize(Vector3.Cross(right, forward));
        Visible.Clear();
        Collect(scene.GameObjects, camera.Position, forward);

        if (Visible.Count == 0) return;

        // Transparent particles blend back to front, including different emitters.
        Visible.Sort((a, b) => b.Depth.CompareTo(a.Depth));

        if (_instances.Length < Visible.Count) Array.Resize(ref _instances, Visible.Count);

        for (var i = 0; i < Visible.Count; i++)
        {
            var particle = Visible[i];
            var position = particle.Position;
            var color = particle.Color;

            // DrawMeshInstanced accepts native raylib matrices. We use its first two
            // columns as instance data instead of a transform: position/size and RGBA.
            _instances[i] = new Matrix4x4(
                position.X, color.X, 0, 0,
                position.Y, color.Y, 0, 0,
                position.Z, color.Z, 0, 0,
                particle.Size, color.W, 0, 1);
        }

        Raylib.SetShaderValue(_shader, _rightLocation, right, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_shader, _upLocation, up, ShaderUniformDataType.Vec3);
        Rlgl.DrawRenderBatchActive();
        Raylib.BeginBlendMode(BlendMode.Alpha);
        Rlgl.DisableDepthMask();
        Rlgl.DisableBackfaceCulling();

        try
        {
            Raylib.DrawMeshInstanced(_mesh, _material, _instances, Visible.Count);
        }
        finally
        {
            Rlgl.EnableBackfaceCulling();
            Rlgl.EnableDepthMask();
            Raylib.EndBlendMode();
        }

    }

    private static void Collect(IEnumerable<GameObject> objects, Vector3 cameraPosition, Vector3 forward)
    {
        foreach (var owner in objects)
        {
            foreach (var system in owner.Components.OfType<ParticleSystemComponent>())
            {
                foreach (var particle in system.Particles)
                {
                    var position = particle.VisiblePosition;
                    var size = system.GetSize(particle);
                    var color = system.GetColor(particle);
                    var depth = Vector3.Dot(position - cameraPosition, forward);

                    if (size <= 0 || color.W <= 0 || depth <= 0) continue;

                    Visible.Add((position, size, color, depth));
                }

            }

            if (owner.Children != null) Collect(owner.Children, cameraPosition, forward);

        }

    }

    public static void Unload()
    {
        if (!_initialized) return;

        Raylib.UnloadMesh(_mesh);
        // Raylib unloads the material's shader; it is owned only by this renderer.
        Raylib.UnloadMaterial(_material);
        Visible.Clear();
        _instances = [];
        _initialized = false;
    }
}
