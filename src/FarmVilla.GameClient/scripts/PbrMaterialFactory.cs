using System.Collections.Generic;
using Godot;

namespace FarmVilla.GameClient;

/// <summary>
/// Builds high-resolution CC0 Poly Haven 2K PBR StandardMaterial3D materials (Albedo + OpenGL Normal + Roughness)
/// so terrain, roofs, stone, timber, soil and plaster render crisp, smooth, and photorealistic without pixelation.
/// </summary>
public static class PbrMaterialFactory
{
    private static readonly Dictionary<string, Texture2D?> TexCache = new();

    private static Texture2D? Load(string fileName)
    {
        if (TexCache.TryGetValue(fileName, out var cached))
            return cached;

        var pbrPath = $"res://assets/pbr/{fileName}";
        if (ResourceLoader.Exists(pbrPath))
        {
            var t = GD.Load<Texture2D>(pbrPath);
            TexCache[fileName] = t;
            return t;
        }

        var texPath = $"res://assets/textures/{fileName}";
        var fallback = ResourceLoader.Exists(texPath) ? GD.Load<Texture2D>(texPath) : null;
        TexCache[fileName] = fallback;
        return fallback;
    }

    public static StandardMaterial3D Create(
        string pbrPrefix,
        Color tint,
        float uvScale = 2.0f,
        float roughnessScale = 0.9f,
        float normalScale = 0.9f,
        bool triplanar = true)
    {
        var diff = Load($"{pbrPrefix}_diff.jpg");
        var nor = Load($"{pbrPrefix}_nor.jpg");
        var rough = Load($"{pbrPrefix}_rough.jpg");

        var mat = new StandardMaterial3D
        {
            AlbedoColor = tint,
            AlbedoTexture = diff,
            Roughness = roughnessScale,
            Uv1Scale = new Vector3(uvScale, uvScale, uvScale),
            Uv1Triplanar = triplanar,
            Uv1WorldTriplanar = triplanar,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
        };

        if (nor is not null)
        {
            mat.NormalEnabled = true;
            mat.NormalTexture = nor;
            mat.NormalScale = normalScale;
        }

        if (rough is not null)
        {
            mat.RoughnessTexture = rough;
        }

        return mat;
    }

    public static StandardMaterial3D CreateWater(Color color, float alpha = 0.84f)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = new Color(color.R, color.G, color.B, alpha),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.06f,
            Metallic = 0.14f,
            RimEnabled = true,
            Rim = 0.25f,
            RimTint = 0.6f
        };
    }
}
