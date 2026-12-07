using System.IO;
using UnityEditor;
using UnityEngine;

// =====================================================================
//  Tự cấu hình ảnh trong Assets/Art/KenneyUI khi import:
//  Sprite, không nén (nét), và viền 9 mảnh để kéo giãn thanh/bảng không bị méo.
// =====================================================================
public class KenneyUIImport : AssetPostprocessor
{
    public const string Root = "Assets/Art/KenneyUI/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root)) return;
        Configure((TextureImporter)assetImporter, assetPath);
    }

    // true nếu có thay đổi
    public static bool Configure(TextureImporter ti, string path)
    {
        var border = BorderFor(Path.GetFileNameWithoutExtension(path));
        bool changed = ti.textureType != TextureImporterType.Sprite
                    || ti.spriteImportMode != SpriteImportMode.Single
                    || ti.mipmapEnabled
                    || ti.textureCompression != TextureImporterCompression.Uncompressed
                    || ti.spriteBorder != border;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.filterMode = FilterMode.Bilinear;
        ti.spriteBorder = border;
        return changed;
    }

    // Viền (trái, dưới, phải, trên) theo tên file của Kenney UI Pack Space
    public static Vector4 BorderFor(string n)
    {
        if (n.StartsWith("bar_"))
        {
            if (n.EndsWith("_l") || n.EndsWith("_m") || n.EndsWith("_r") || n.EndsWith("_square")) return Vector4.zero;
            return n.Contains("large") ? new Vector4(12, 0, 12, 0) : new Vector4(8, 0, 8, 0);
        }
        if (n.StartsWith("button_square_header"))
        {
            // phần tab màu ở góc trên-trái giữ nguyên, chỉ kéo phần thân
            bool rect = n.Contains("rectangle");
            return rect ? new Vector4(165, 14, 14, 30) : new Vector4(14, 14, 14, 30);
        }
        if (n.StartsWith("button_rectangle") || n.StartsWith("button_square")) return new Vector4(14, 18, 14, 14);
        if (n.StartsWith("panel_")) return new Vector4(18, 18, 18, 18);
        return Vector4.zero;
    }

    // Áp lại cho ảnh đã import trước khi có script này
    public static void Ensure(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && Configure(ti, path)) ti.SaveAndReimport();
    }
}
