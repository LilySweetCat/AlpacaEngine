using System.Numerics;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components.Particle;
using AlpacaEngine.Managers;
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
    private static int _texturedLocation;
    private static Texture2D _defaultTexture;
    private static Matrix4x4[] _instances = [];
    private static readonly List<(Vector3 Position, float Size, Vector4 Color, float Depth, Texture2D Texture)> Visible = [];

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
        _texturedLocation = Raylib.GetShaderLocation(_shader, "hasTexture");
        _mesh = Raylib.GenMeshPlane(1, 1, 1, 1);
        _material = Raylib.LoadMaterialDefault();
        _material.Shader = _shader;
        _defaultTexture = _material.Maps[(int)MaterialMapIndex.Albedo].Texture;
        _initialized = true;
    }

    public static unsafe void Draw(Scene scene, Camera3D camera)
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

        Raylib.SetShaderValue(_shader, _rightLocation, right, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_shader, _upLocation, up, ShaderUniformDataType.Vec3);
        Rlgl.DrawRenderBatchActive();
        Raylib.BeginBlendMode(BlendMode.Alpha);
        Rlgl.DisableDepthMask();
        Rlgl.DisableBackfaceCulling();

        try
        {
            var start = 0;

            while (start < Visible.Count)
            {
                var texture = Visible[start].Texture;
                var end = start;

                // Only batch adjacent textures: grouping all particles by texture would break blending order.
                while (end < Visible.Count && Visible[end].Texture.Id == texture.Id)
                {
                    var particle = Visible[end];
                    var position = particle.Position;
                    var color = particle.Color;

                    // The shader uses two native matrix columns as position/size and RGBA data.
                    _instances[end - start] = new Matrix4x4(
                        position.X, color.X, 0, 0,
                        position.Y, color.Y, 0, 0,
                        position.Z, color.Z, 0, 0,
                        particle.Size, color.W, 0, 1);
                    end++;
                }

                _material.Maps[(int)MaterialMapIndex.Albedo].Texture = texture.Id == 0 ? _defaultTexture : texture;
                Raylib.SetShaderValue(_shader, _texturedLocation, texture.Id == 0 ? 0 : 1, ShaderUniformDataType.Int);
                Raylib.DrawMeshInstanced(_mesh, _material, _instances, end - start);
                start = end;
            }
        }
        finally
        {
            // TextureManager owns selected textures; the material must never unload them.
            _material.Maps[(int)MaterialMapIndex.Albedo].Texture = _defaultTexture;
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
                var texture = default(Texture2D);

                if (system.Particles.Count > 0 && !string.IsNullOrWhiteSpace(system.TexturePath))
                    TextureManager.TryGet(system.TexturePath, out texture);

                foreach (var particle in system.Particles)
                {
                    var position = particle.VisiblePosition;
                    var size = system.GetSize(particle);
                    var color = system.GetColor(particle);
                    var depth = Vector3.Dot(position - cameraPosition, forward);

                    if (size <= 0 || color.W <= 0 || depth <= 0) continue;

                    Visible.Add((position, size, color, depth, texture));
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
