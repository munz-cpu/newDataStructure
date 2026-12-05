using UnityEditor;
using UnityEngine;

public sealed class FacilityArtImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        bool motion = assetPath == "Assets/DivineWar/Resources/Buildings/specialist_motion.png";
        bool mining = assetPath == "Assets/DivineWar/Resources/Buildings/mining.png";
        bool deepMining = assetPath == "Assets/DivineWar/Resources/Buildings/deep_mining.png";
        if (!motion && !mining && !deepMining && assetPath != "Assets/DivineWar/Resources/Buildings/facilities.png"
            && assetPath != "Assets/DivineWar/Resources/Buildings/specialists.png") return;
        bool units = assetPath.EndsWith("specialists.png");
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 48;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = motion ? 4096 : 2048;
        if (motion)
        {
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            const int directions = 32, frames = 19;
            var motionSprites = new SpriteMetaData[directions * frames];
            for (int direction = 0; direction < directions; direction++)
            for (int frame = 0; frame < frames; frame++)
            {
                int index = direction * frames + frame;
                motionSprites[index] = new SpriteMetaData {
                    name = $"specialist_motion_{index:D3}",
                    rect = new Rect(direction * 80, (frames - frame - 1) * 88, 80, 88),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = new Vector2(34f / 80, 24f / 88)
                };
            }
#pragma warning disable 618
            importer.spritesheet = motionSprites;
#pragma warning restore 618
            return;
        }
        int size = units ? 80 : 160, rows = units || mining || deepMining ? 4 : 10;
        string prefix = units ? "specialist" : mining ? "mining" : deepMining ? "deep_mining" : "facility";
        var sprites = new SpriteMetaData[rows * 8];
        for (int row = 0; row < rows; row++)
        for (int dir = 0; dir < 8; dir++)
            sprites[row * 8 + dir] = new SpriteMetaData {
                name = $"{prefix}_{row * 8 + dir:D3}",
                rect = new Rect(dir * size, (rows - row - 1) * size, size, size),
                alignment = (int)SpriteAlignment.Custom,
                pivot = units ? new Vector2(34f / 80, 24f / 80) : new Vector2(.5f, 30f / 160)
            };
#pragma warning disable 618
        importer.spritesheet = sprites;
#pragma warning restore 618
    }
}
