using System.Collections.Generic;
using Godot;

namespace FarmVilla.GameClient;

/// <summary>
/// Safe loader & instantiator for imported Kenney .glb 3D models.
/// </summary>
public static class GlbHelper
{
    private static readonly Dictionary<string, PackedScene?> Cache = new();

    public static Node3D? Spawn(Node3D parent, string resPath, Vector3 position, Vector3 scale, float rotYDeg = 0f, string? name = null)
    {
        if (!Cache.TryGetValue(resPath, out var scene))
        {
            scene = ResourceLoader.Exists(resPath) ? GD.Load<PackedScene>(resPath) : null;
            Cache[resPath] = scene;
        }

        if (scene is null) return null;

        var instance = scene.Instantiate<Node3D>();
        if (!string.IsNullOrWhiteSpace(name))
            instance.Name = name;
        instance.Position = position;
        instance.Scale = scale;
        instance.RotationDegrees = new Vector3(0, rotYDeg, 0);
        if (!resPath.Contains("/realistic/", System.StringComparison.OrdinalIgnoreCase))
            NormalizeMaterials(instance, resPath);
        parent.AddChild(instance);
        return instance;
    }

    private static void NormalizeMaterials(Node node, string resPath)
    {
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            var isWheat = resPath.Contains("wheat", System.StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var mat = mi.GetActiveMaterial(i) as StandardMaterial3D ?? mi.Mesh.SurfaceGetMaterial(i) as StandardMaterial3D;
                if (mat is null) continue;

                var copy = (StandardMaterial3D)mat.Duplicate();
                if (copy.MetallicTexture is null && copy.Metallic > 0.25f)
                {
                    copy.Metallic = 0.0f;
                    if (copy.Roughness > 0.95f || copy.Roughness < 0.35f)
                        copy.Roughness = 0.82f;
                }

                // Fix Kenney Nature Kit exports that have flat/white/dark _defaultMat or raw metallic surface colors
                if (copy.AlbedoTexture is null)
                {
                    var matName = (mat.ResourceName ?? string.Empty).ToLowerInvariant();
                    if (isWheat && (matName.Contains("default") || copy.AlbedoColor.R > 0.85f && copy.AlbedoColor.G > 0.85f))
                    {
                        copy.AlbedoColor = new Color("#DFB448");
                        copy.Roughness = 0.85f;
                    }
                    else if (matName == "grass")
                    {
                        copy.AlbedoColor = new Color("#55963E");
                    }
                    else if (matName == "corn")
                    {
                        copy.AlbedoColor = new Color("#F2C43E");
                    }
                    else if (matName == "wood")
                    {
                        copy.AlbedoColor = new Color("#9C683D");
                    }
                    else if (matName == "woodbark")
                    {
                        copy.AlbedoColor = new Color("#6D4527");
                    }
                    else if (matName == "woodinner")
                    {
                        copy.AlbedoColor = new Color("#DFB74E");
                    }
                    else if (matName == "stone")
                    {
                        copy.AlbedoColor = new Color("#8E9189");
                    }
                    else if (matName == "stonedark")
                    {
                        copy.AlbedoColor = new Color("#666964");
                    }
                    else if (matName == "dirt")
                    {
                        copy.AlbedoColor = new Color("#7E5637");
                    }
                    else if (matName == "dirtdark")
                    {
                        copy.AlbedoColor = new Color("#5D3D24");
                    }
                }

                mi.SetSurfaceOverrideMaterial(i, copy);
            }
        }

        foreach (Node child in node.GetChildren())
            NormalizeMaterials(child, resPath);
    }
}
