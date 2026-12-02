using System.Numerics;
using AlpacaEngine.GameObjects;

namespace AlpacaEngine;

public class Scene
{
    public string Name { get; set; } = "New Scene";

    public Vector3 BackgroundColor = Vector3.Zero;

    public List<GameObject> GameObjects { get; set; } = []; // default scene

    public void Process(float deltaTime)
    {
        ProcessGameObjects(GameObjects, deltaTime);
    }

    private static void ProcessGameObjects(List<GameObject> gameObjects, float deltaTime)
    {
        foreach (var gameObject in gameObjects)
        {
            gameObject.Process(deltaTime);

            if (gameObject.Children != null)
            {
                ProcessGameObjects(gameObject.Children, deltaTime);
            }
        }
    }
}
