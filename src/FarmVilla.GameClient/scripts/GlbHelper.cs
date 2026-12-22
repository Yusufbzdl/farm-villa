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
                    else if (matName.Contains("leaf") || matName.Contains("foliage") || matName.Contains("pine") || (resPath.Contains("tree_") && copy.AlbedoColor.R > 0.75f && copy.AlbedoColor.G > 0.75f))
                    {
                        copy.AlbedoColor = resPath.Contains("pine") ? new Color("#2D6B36") : new Color("#3E8E3A");
                        copy.Roughness = 0.86f;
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

    /// <summary>Applies GPU vertex wind sway to foliage/leaf/crop surfaces while preserving PBR textures.</summary>
    public static void ApplyWindSway(Node node, float swayStrength = 0.07f, bool leavesOnly = true)
    {
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var mat = mi.GetActiveMaterial(i) as StandardMaterial3D ?? mi.Mesh.SurfaceGetMaterial(i) as StandardMaterial3D;
                if (mat is null) continue;
                var mName = (mat.ResourceName ?? string.Empty).ToLowerInvariant();
                var nName = mi.Name.ToString().ToLowerInvariant();
                if (leavesOnly && !mName.Contains("leaf") && !mName.Contains("leaves") && !mName.Contains("foliage")
                    && !mName.Contains("needle") && !mName.Contains("frond") && !mName.Contains("grass")
                    && !nName.Contains("leaf") && !nName.Contains("canopy") && mat.Transparency == BaseMaterial3D.TransparencyEnum.Disabled)
                {
                    continue;
                }
                mi.SetSurfaceOverrideMaterial(i, PbrMaterialFactory.CreateWindSwayMaterial(mat.AlbedoTexture, mat.NormalTexture, mat.AlbedoColor, swayStrength));
            }
        }
        foreach (Node child in node.GetChildren())
            ApplyWindSway(child, swayStrength, leavesOnly);
    }

    /// <summary>Tints foliage/leaf surfaces of stylized GLB trees while keeping bark/trunk natural and applying subtle wind sway.</summary>
    public static void TintFoliage(Node node, Color canopyTint, float swayStrength = 0.045f)
    {
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var mat = mi.GetActiveMaterial(i) as StandardMaterial3D ?? mi.Mesh.SurfaceGetMaterial(i) as StandardMaterial3D;
                if (mat is null) continue;
                var mName = (mat.ResourceName ?? string.Empty).ToLowerInvariant();
                if (mName.Contains("wood") || mName.Contains("bark") || mName.Contains("trunk") || mName.Contains("dirt"))
                    continue;
                var copy = PbrMaterialFactory.CreateWindSwayMaterial(mat.AlbedoTexture, mat.NormalTexture, canopyTint, swayStrength);
                mi.SetSurfaceOverrideMaterial(i, copy);
            }
        }
        foreach (Node child in node.GetChildren())
            TintFoliage(child, canopyTint, swayStrength);
    }

    public static bool TryPlayAnimation(Node node, string? preferred = null)
    {
        if (node is AnimationPlayer ap)
        {
            var anims = ap.GetAnimationList();
            if (anims.Length > 0)
            {
                var pick = anims[0];
                if (!string.IsNullOrEmpty(preferred))
                {
                    foreach (var a in anims)
                    {
                        if (a.Contains(preferred, System.StringComparison.OrdinalIgnoreCase)) { pick = a; break; }
                    }
                }
                ap.Play(pick);
                return true;
            }
        }
        foreach (Node child in node.GetChildren())
        {
            if (TryPlayAnimation(child, preferred)) return true;
        }
        return false;
    }
}
