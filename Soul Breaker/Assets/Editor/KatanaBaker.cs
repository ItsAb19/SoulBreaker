using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.U2D.Sprites;

// Rebuild after changing pose keys, pixel art or frame counts.
public static class KatanaBaker
{
    const int Columns = 16;
    const int W = KatanaPixels.Width, H = KatanaPixels.Height;
    const string Prefab = "Assets/Prefabs/Player.prefab";
    static readonly KatanaMove[] Moves = (KatanaMove[])Enum.GetValues(typeof(KatanaMove));

    [MenuItem("Tools/Soul Breaker/Rebuild Katana Sheets")]
    public static void Build()
    {
        var fighter = Bake(false);
        var ronin = Bake(true);
        var go = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            if (go.TryGetComponent(out Animator legacy))
                UnityEngine.Object.DestroyImmediate(legacy);
            if (!go.TryGetComponent<SoulBreakerCombat>(out _)) go.AddComponent<SoulBreakerCombat>();
            if (!go.TryGetComponent(out KatanaView view)) view = go.AddComponent<KatanaView>();
            view.AssignSheets(fighter,ronin);
            if (!PrefabUtility.SaveAsPrefabAsset(go,Prefab))
                throw new InvalidOperationException("Failed to update player.");
        }
        finally { PrefabUtility.UnloadPrefabContents(go); }
        AssetDatabase.SaveAssets();
        Debug.Log($"Katana sheets rebuilt. {fighter.Length} frames per character.");
    }

    static Sprite[] Bake(bool ronin)
    {
        string path = ronin ? "Assets/Art/RoninKatana.png" : "Assets/Art/FighterKatana.png";
        int count = Moves.Sum(move=>KatanaMoves.Get(move).frames);
        int rows = (count+Columns-1)/Columns;
        var ink = new KatanaPixels();
        var sheet = new Texture2D(W*Columns,H*rows,TextureFormat.RGBA32,false);
        var rects = new SpriteRect[count];
        try
        {
            sheet.SetPixels32(new Color32[sheet.width*sheet.height]);
            foreach (var move in Moves)
            {
                int start = KatanaMoves.StartIndex(move);
                for (int i=0;i<KatanaMoves.Get(move).frames;i++)
                {
                    ink.Draw(KatanaPose.Sample(move,i),move,i,ronin);
                    if (ink.Clipped) throw new InvalidOperationException($"Frame outside cell: {move} {i}");
                    int n = start+i, x = n%Columns*W, y = (rows-1-n/Columns)*H;
                    sheet.SetPixels32(x,y,W,H,ink.pixels);
                    rects[n] = new SpriteRect {
                        name = $"{move}_{i:00}", rect = new Rect(x,y,W,H), alignment = SpriteAlignment.Custom,
                        pivot = new Vector2(KatanaPixels.PivotX/(float)W,KatanaPixels.PivotY/(float)H)
                    };
                }
            }
            File.WriteAllBytes(path,sheet.EncodeToPNG());
        }
        finally { UnityEngine.Object.DestroyImmediate(sheet); }

        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = KatanaMoves.PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 4096;
        importer.alphaIsTransparency = true;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteGenerateFallbackPhysicsShape = false;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(AssetImporter.GetAtPath(path));
        provider.InitSpriteEditorDataProvider();
        var old = provider.GetSpriteRects().ToDictionary(r=>r.name);
        foreach (var r in rects)
            r.spriteID = old.TryGetValue(r.name,out var existing) ? existing.spriteID : GUID.Generate();
        provider.SetSpriteRects(rects);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
            rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)).ToArray());
        provider.Apply();
        AssetImporter.GetAtPath(path).SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s=>s.name);
        return rects.Select(r=>sprites[r.name]).ToArray();
    }
}
