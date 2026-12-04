using System.Text.Json.Serialization;
using AlpacaEngine.GameObjects.Components.Particle;

namespace AlpacaEngine.GameObjects.Components;

[JsonPolymorphic]
[JsonDerivedType(typeof(ModelRenderComponent), "modelRenderer")]
[JsonDerivedType(typeof(SunLightSourceComponent), "sunLight")]
[JsonDerivedType(typeof(ParticleSystemComponent), "particleSystem")]
public interface IComponent
{
    // Copy editable settings; runtime resources and editor widgets have their own lifetime.
    public IComponent Copy();

    public void DrawOnInspector();

    public void Process(GameObject gameObject, float deltaTime);

    public void Render(GameObject gameObject);

    public void RenderOnSelected(GameObject gameObject);
}
