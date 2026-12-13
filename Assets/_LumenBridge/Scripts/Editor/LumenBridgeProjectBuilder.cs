using System;
using System.Collections.Generic;
using System.IO;
using LumenBridge.Feedback;
using LumenBridge.Input;
using LumenBridge.Level;
using LumenBridge.Light;
using LumenBridge.Platform;
using LumenBridge.Sleepwalker;
using LumenBridge.UI;
using Portfolio.Core.Events;
using Portfolio.Core.Pooling;
using Portfolio.Core.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.Tilemaps;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace LumenBridge.Editor
{
    /// <summary>
    /// One-click &amp; CLI (-executeMethod LumenBridge.Editor.LumenBridgeProjectBuilder.BuildAllFromCli)
    /// project configurator that imports all textures/audio with mobile presets, packs Sprite Atlases,
    /// creates prefabs, builds Core/Title/LevelMap and L01-L10 scenes, and sets EditorBuildSettings.
    /// </summary>
    public static class LumenBridgeProjectBuilder
    {
        private const string ArtRoot = "Assets/_LumenBridge/Art";
        private const string AudioRoot = "Assets/_LumenBridge/Audio";
        private const string DataRoot = "Assets/_LumenBridge/Data";
        private const string PrefabRoot = "Assets/_LumenBridge/Prefabs";
        private const string SceneRoot = "Assets/_LumenBridge/Scenes";

        private static int _worldLayer;
        private static int _beamLayer;
        private static int _nellLayer;
        private static int _opticLayer;
        private static int _triggersLayer;

        [MenuItem("LumenBridge/Build Entire Project (Assets, Prefabs, Scenes)")]
        public static void BuildAllMenu()
        {
            BuildAll();
            Debug.Log("[LumenBridgeProjectBuilder] Full project build completed successfully!");
        }

        public static void BuildAllFromCli()
        {
            try
            {
                BuildAll();
                Debug.Log("[LumenBridgeProjectBuilder] CLI BuildAll completed cleanly.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LumenBridgeProjectBuilder] BuildAll failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        public static void BuildAll()
        {
            ResolveLayers();
            ConfigureProjectSettings();
            ConfigureAllImporters();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            TMP_FontAsset headingFont;
            TMP_FontAsset bodyFont;
            CreateTmpFonts(out headingFont, out bodyFont);

            CreateAtlases();
            Material beamMat = CreateBeamMaterial();
            Material additiveGlowMat = CreateGlowMaterial();

            SleepwalkerTuning tuning = CreateTuningAsset();
            UITheme theme = CreateThemeAsset();
            EventAssets events = CreateEventAssets();

            RuleTile bedroomTile = CreateRuleTile("RuleTile_Bedroom", $"{ArtRoot}/Tiles/tiles_bedroom.png");
            RuleTile rooftopsTile = CreateRuleTile("RuleTile_Rooftops", $"{ArtRoot}/Tiles/tiles_rooftops.png");
            RuleTile dreamskyTile = CreateRuleTile("RuleTile_DreamSky", $"{ArtRoot}/Tiles/tiles_dreamsky.png");

            CreateAllPrefabs(tuning, additiveGlowMat);
            CreateLevelDefinitions();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            BuildCoreScene();
            BuildTitleScene();
            BuildLevelMapScene();
            BuildAllTenLevelScenes();

            RegisterScenesInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ResolveLayers()
        {
            _worldLayer = LayerMask.NameToLayer("World");
            _beamLayer = LayerMask.NameToLayer("Beam");
            _nellLayer = LayerMask.NameToLayer("Nell");
            _opticLayer = LayerMask.NameToLayer("Optic");
            _triggersLayer = LayerMask.NameToLayer("Triggers");
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.productName = "Lumen Bridge";
            PlayerSettings.companyName = "TechinPortfolio";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.gcIncremental = true;
            PlayerSettings.stripEngineCode = true;

            // Android settings
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.High);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            // iOS settings
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.High);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });

            // Physics2D matrix: turn everything off except (Nell, World), (Nell, Beam), (Nell, Triggers)
            Physics2D.autoSyncTransforms = false;
            Physics2D.queriesStartInColliders = false;
            for (int a = 0; a < 32; a++)
            {
                for (int b = a; b < 32; b++)
                {
                    bool interact = (a == _nellLayer && (b == _worldLayer || b == _beamLayer || b == _triggersLayer)) ||
                                    (b == _nellLayer && (a == _worldLayer || a == _beamLayer || a == _triggersLayer));
                    Physics2D.IgnoreLayerCollision(a, b, !interact);
                }
            }
        }

        private static void ConfigureAllImporters()
        {
            // Nell & Props: Tight, 128 PPU, Bilinear, Clamp, Mips Off, RW Off, Max 256, ASTC 6x6
            ConfigureTextureFolder($"{ArtRoot}/Nell", SpriteImportMode.Single, 128, SpriteMeshType.Tight, TextureWrapMode.Clamp, 256, TextureImporterFormat.ASTC_6x6, false);
            ConfigureTextureFolder($"{ArtRoot}/Props", SpriteImportMode.Single, 128, SpriteMeshType.Tight, TextureWrapMode.Clamp, 256, TextureImporterFormat.ASTC_6x6, false);

            // Tiles: Multiple 3x3 128px grid, FullRect, 128 PPU, Max 512, ASTC 6x6
            ConfigureTileset($"{ArtRoot}/Tiles/tiles_bedroom.png");
            ConfigureTileset($"{ArtRoot}/Tiles/tiles_rooftops.png");
            ConfigureTileset($"{ArtRoot}/Tiles/tiles_dreamsky.png");

            // Backgrounds: FullRect, 128 PPU, Max 2048, ASTC 8x8
            ConfigureTextureFolder($"{ArtRoot}/Backgrounds", SpriteImportMode.Single, 128, SpriteMeshType.FullRect, TextureWrapMode.Clamp, 2048, TextureImporterFormat.ASTC_8x8, false);

            // UI sprites & large UI art
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{ArtRoot}/UI" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(p);
                bool isLarge = file == "ui_title_art" || file == "ui_win_art" || file == "ui_complete_art" || file.StartsWith("app_icon");
                int maxSize = file == "ui_title_art" ? 2048 : (isLarge ? 1024 : 256);
                TextureImporterFormat fmt = isLarge ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4;
                Vector4 border = Vector4.zero;
                if (file == "ui_panel") border = new Vector4(64, 64, 64, 64);
                else if (file == "ui_button_pill") border = new Vector4(56, 40, 56, 40);
                ConfigureSingleTexture(p, SpriteImportMode.Single, 100, SpriteMeshType.FullRect, TextureWrapMode.Clamp, maxSize, fmt, border, file == "app_icon_foreground" || !isLarge);
            }

            // Generated beam & glow
            ConfigureSingleTexture($"{ArtRoot}/Generated/tex_beam.png", SpriteImportMode.Single, 128, SpriteMeshType.FullRect, TextureWrapMode.Repeat, 128, TextureImporterFormat.ASTC_4x4, Vector4.zero, true);
            ConfigureSingleTexture($"{ArtRoot}/Generated/vfx_glow_soft.png", SpriteImportMode.Single, 128, SpriteMeshType.FullRect, TextureWrapMode.Clamp, 128, TextureImporterFormat.ASTC_4x4, Vector4.zero, true);

            // Audio importers
            ConfigureAudioFolder($"{AudioRoot}/Music", AudioClipLoadType.Streaming, AudioCompressionFormat.Vorbis, 0.5f, false);
            ConfigureAudioFolder($"{AudioRoot}/SFX", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM, 1.0f, true);
        }

        private static void ConfigureTextureFolder(string folder, SpriteImportMode mode, float ppu, SpriteMeshType meshType, TextureWrapMode wrap, int maxSize, TextureImporterFormat astc, bool alphaIsTransparency)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                bool isNell = folder.EndsWith("/Nell");
                ConfigureSingleTexture(path, mode, ppu, meshType, wrap, maxSize, astc, Vector4.zero, true, isNell ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f));
            }
        }

        private static void ConfigureSingleTexture(
            string path,
            SpriteImportMode mode,
            float ppu,
            SpriteMeshType meshType,
            TextureWrapMode wrap,
            int maxSize,
            TextureImporterFormat astcFormat,
            Vector4 border,
            bool alphaTransparency,
            Vector2? customPivot = null)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = mode;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = FilterMode.Bilinear;
            imp.wrapMode = wrap;
            imp.mipmapEnabled = false;
            imp.isReadable = false;
            imp.alphaIsTransparency = alphaTransparency;
            imp.maxTextureSize = maxSize;

            TextureImporterSettings settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = meshType;
            settings.spriteExtrude = 1;
            if (customPivot.HasValue)
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = customPivot.Value;
            }
            if (border != Vector4.zero)
            {
                settings.spriteBorder = border;
            }
            imp.SetTextureSettings(settings);

            var androidPlat = imp.GetPlatformTextureSettings("Android");
            androidPlat.overridden = true;
            androidPlat.maxTextureSize = maxSize;
            androidPlat.format = astcFormat;
            imp.SetPlatformTextureSettings(androidPlat);

            var iosPlat = imp.GetPlatformTextureSettings("iPhone");
            iosPlat.overridden = true;
            iosPlat.maxTextureSize = maxSize;
            iosPlat.format = astcFormat;
            imp.SetPlatformTextureSettings(iosPlat);

            imp.SaveAndReimport();
        }

        private static void ConfigureTileset(string path)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = 128f;
            imp.filterMode = FilterMode.Bilinear;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = false;
            imp.isReadable = false;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize = 512;

            TextureImporterSettings settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(settings);

            // Slice 3x3 at 128px (origin bottom-left in Unity sprite rects)
            List<SpriteMetaData> metas = new List<SpriteMetaData>(9);
            string baseName = Path.GetFileNameWithoutExtension(path);
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    int idx = row * 3 + col;
                    metas.Add(new SpriteMetaData
                    {
                        name = $"{baseName}_{idx}",
                        rect = new Rect(col * 128, (2 - row) * 128, 128, 128),
                        alignment = (int)SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f)
                    });
                }
            }
#pragma warning disable CS0618
            imp.spritesheet = metas.ToArray();
#pragma warning restore CS0618

            var androidPlat = imp.GetPlatformTextureSettings("Android");
            androidPlat.overridden = true;
            androidPlat.maxTextureSize = 512;
            androidPlat.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(androidPlat);

            var iosPlat = imp.GetPlatformTextureSettings("iPhone");
            iosPlat.overridden = true;
            iosPlat.maxTextureSize = 512;
            iosPlat.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(iosPlat);

            imp.SaveAndReimport();
        }

        private static void ConfigureAudioFolder(string folder, AudioClipLoadType loadType, AudioCompressionFormat compression, float quality, bool forceMono)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioImporter imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp == null) continue;
                imp.forceToMono = forceMono;
                AudioImporterSampleSettings ss = imp.defaultSampleSettings;
                ss.loadType = loadType;
                ss.compressionFormat = compression;
                ss.quality = quality;
                // GDD: SFX are mono 22.05 kHz; music keeps 44.1 kHz stereo.
                ss.sampleRateSetting = forceMono ? AudioSampleRateSetting.OverrideSampleRate : AudioSampleRateSetting.OptimizeSampleRate;
                if (forceMono) ss.sampleRateOverride = 22050;
                imp.defaultSampleSettings = ss;
                imp.SaveAndReimport();
            }
        }

        private static void CreateTmpFonts(out TMP_FontAsset headingFont, out TMP_FontAsset bodyFont)
        {
            if (!Directory.Exists("Assets/TextMesh Pro"))
            {
                string[] uguiDirs = Directory.GetDirectories("Library/PackageCache", "com.unity.ugui*");
                if (uguiDirs.Length > 0)
                {
                    string pkgPath = Path.Combine(uguiDirs[0], "Package Resources", "TMP Essential Resources.unitypackage");
                    if (File.Exists(pkgPath))
                    {
                        AssetDatabase.ImportPackage(pkgPath, false);
                        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    }
                }
            }

            string balooPath = $"{ArtRoot}/UI/Fonts/Baloo2.ttf";
            string nunitoPath = $"{ArtRoot}/UI/Fonts/Nunito.ttf";
            string balooAssetPath = $"{ArtRoot}/UI/Fonts/Baloo2 SDF.asset";
            string nunitoAssetPath = $"{ArtRoot}/UI/Fonts/Nunito SDF.asset";

            headingFont = CreateStaticTmpFont(balooPath, balooAssetPath);
            bodyFont = CreateStaticTmpFont(nunitoPath, nunitoAssetPath);

            // Fallback to TMP default font if needed
            if (headingFont == null) headingFont = TMP_Settings.defaultFontAsset;
            if (bodyFont == null) bodyFont = TMP_Settings.defaultFontAsset;
        }

        private static TMP_FontAsset CreateStaticTmpFont(string ttfPath, string outAssetPath)
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outAssetPath);
            if (existing != null) return existing;

            Font srcFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (srcFont == null) return null;

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                srcFont,
                64,
                6,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic);
            if (fontAsset == null) return null;

            string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,!?:'\"()-+/°";
            fontAsset.TryAddCharacters(chars, out _);
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;

            AssetDatabase.CreateAsset(fontAsset, outAssetPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = fontAsset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            EditorUtility.SetDirty(fontAsset);
            return fontAsset;
        }

        private static void CreateAtlases()
        {
            CreateSingleAtlas($"{ArtRoot}/Atlases/Atlas_Nell.spriteatlasv2", $"{ArtRoot}/Nell", 1024, TextureImporterFormat.ASTC_6x6);
            CreateSingleAtlas($"{ArtRoot}/Atlases/Atlas_Props.spriteatlasv2", $"{ArtRoot}/Props", 1024, TextureImporterFormat.ASTC_6x6);
            CreateSingleAtlas($"{ArtRoot}/Atlases/Atlas_Tiles.spriteatlasv2", $"{ArtRoot}/Tiles", 1024, TextureImporterFormat.ASTC_6x6);
            CreateSingleAtlas($"{ArtRoot}/Atlases/Atlas_UI.spriteatlasv2", $"{ArtRoot}/UI", 2048, TextureImporterFormat.ASTC_4x4);
        }

        private static void CreateSingleAtlas(string atlasPath, string packFolder, int maxSize, TextureImporterFormat astc)
        {
            SpriteAtlasAsset atlas = new SpriteAtlasAsset();

            atlas.SetIncludeInBuild(true);
            atlas.SetPackingSettings(new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                enableRotation = false,
                enableTightPacking = false,
                padding = 4
            });
            atlas.SetTextureSettings(new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear
            });
            atlas.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = maxSize,
                format = astc
            });
            atlas.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = maxSize,
                format = astc
            });

            UnityEngine.Object folderObj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(packFolder);
            if (folderObj != null)
            {
                atlas.Add(new[] { folderObj });
            }

            SpriteAtlasAsset.Save(atlas, atlasPath);
        }

        private static Material CreateBeamMaterial()
        {
            string matPath = $"{ArtRoot}/Generated/BeamAdditive.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("LumenBridge/BeamAdditive");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            Texture2D beamTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtRoot}/Generated/tex_beam.png");
            mat.mainTexture = beamTex;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateGlowMaterial()
        {
            string matPath = $"{ArtRoot}/Generated/GlowAdditive.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("LumenBridge/BeamAdditive");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static SleepwalkerTuning CreateTuningAsset()
        {
            string path = $"{DataRoot}/Tuning/SleepwalkerTuning.asset";
            SleepwalkerTuning t = AssetDatabase.LoadAssetAtPath<SleepwalkerTuning>(path);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<SleepwalkerTuning>();
                AssetDatabase.CreateAsset(t, path);
            }
            EditorUtility.SetDirty(t);
            return t;
        }

        private static UITheme CreateThemeAsset()
        {
            string path = $"{DataRoot}/Tuning/UITheme.asset";
            UITheme t = AssetDatabase.LoadAssetAtPath<UITheme>(path);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<UITheme>();
                AssetDatabase.CreateAsset(t, path);
            }
            EditorUtility.SetDirty(t);
            return t;
        }

        private struct EventAssets
        {
            public GameEventInt StateChanged;
            public GameEventInt StarsChanged;
            public GameEventInt HintsChanged;
            public GameEvent SteepSlope;
            public GameEvent FirstRotated;
            public GameEvent FadeOut;
            public GameEvent FadeIn;
        }

        private static EventAssets CreateEventAssets()
        {
            return new EventAssets
            {
                StateChanged = GetOrCreateSO<GameEventInt>($"{DataRoot}/Events/Ev_StateChanged.asset"),
                StarsChanged = GetOrCreateSO<GameEventInt>($"{DataRoot}/Events/Ev_StarsChanged.asset"),
                HintsChanged = GetOrCreateSO<GameEventInt>($"{DataRoot}/Events/Ev_HintsChanged.asset"),
                SteepSlope = GetOrCreateSO<GameEvent>($"{DataRoot}/Events/Ev_SteepSlopeTooltip.asset"),
                FirstRotated = GetOrCreateSO<GameEvent>($"{DataRoot}/Events/Ev_FirstLampRotated.asset"),
                FadeOut = GetOrCreateSO<GameEvent>($"{DataRoot}/Events/Ev_TransitionFadeOut.asset"),
                FadeIn = GetOrCreateSO<GameEvent>($"{DataRoot}/Events/Ev_TransitionFadeIn.asset"),
            };
        }

        private static T GetOrCreateSO<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static RuleTile CreateRuleTile(string tileName, string texturePath)
        {
            string assetPath = $"{ArtRoot}/Tiles/{tileName}.asset";
            RuleTile ruleTile = AssetDatabase.LoadAssetAtPath<RuleTile>(assetPath);
            if (ruleTile == null)
            {
                ruleTile = ScriptableObject.CreateInstance<RuleTile>();
                AssetDatabase.CreateAsset(ruleTile, assetPath);
            }

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
            Sprite[] grid = new Sprite[9];
            foreach (UnityEngine.Object obj in subAssets)
            {
                if (obj is Sprite spr)
                {
                    int us = spr.name.LastIndexOf('_');
                    if (us >= 0 && int.TryParse(spr.name.Substring(us + 1), out int idx) && idx >= 0 && idx < 9)
                    {
                        grid[idx] = spr;
                    }
                }
            }

            // grid indices: 0=TL, 1=T, 2=TR, 3=L, 4=Center, 5=R, 6=BL, 7=B, 8=BR
            ruleTile.m_DefaultSprite = grid[4];
            ruleTile.m_DefaultColliderType = Tile.ColliderType.Grid;
            ruleTile.m_TilingRules.Clear();

            int T = RuleTile.TilingRuleOutput.Neighbor.This;
            int N = RuleTile.TilingRuleOutput.Neighbor.NotThis;
            int A = 0; // Don't care

            // Order specific corners/edges before center fallback
            AddRule(ruleTile, grid[0], new[] { N, N, A, N, T, A, T, A }); // TL
            AddRule(ruleTile, grid[2], new[] { A, N, N, T, N, A, T, A }); // TR
            AddRule(ruleTile, grid[6], new[] { A, T, A, N, T, N, N, A }); // BL
            AddRule(ruleTile, grid[8], new[] { A, T, A, T, N, A, N, N }); // BR
            AddRule(ruleTile, grid[1], new[] { A, N, A, T, T, A, T, A }); // Top edge
            AddRule(ruleTile, grid[7], new[] { A, T, A, T, T, A, N, A }); // Bottom edge
            AddRule(ruleTile, grid[3], new[] { A, T, A, N, T, A, T, A }); // Left edge
            AddRule(ruleTile, grid[5], new[] { A, T, A, T, N, A, T, A }); // Right edge
            AddRule(ruleTile, grid[4], new[] { A, T, A, T, T, A, T, A }); // Center
            AddRule(ruleTile, grid[1], new[] { A, N, A, N, N, A, N, A }); // Single isolated tile fallback

            EditorUtility.SetDirty(ruleTile);
            return ruleTile;
        }

        private static void AddRule(RuleTile rt, Sprite sprite, int[] neighbors8)
        {
            if (sprite == null) return;
            var rule = new RuleTile.TilingRule();
            rule.m_Sprites[0] = sprite;
            rule.m_ColliderType = Tile.ColliderType.Grid;
            rule.m_NeighborPositions = new List<Vector3Int>
            {
                new Vector3Int(-1, 1, 0), new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 0),
                new Vector3Int(-1, 0, 0),                          new Vector3Int(1, 0, 0),
                new Vector3Int(-1, -1, 0), new Vector3Int(0, -1, 0), new Vector3Int(1, -1, 0)
            };
            rule.m_Neighbors = new List<int>(neighbors8);
            rt.m_TilingRules.Add(rule);
        }

        private struct PrefabAssets
        {
            public GameObject LampFree;
            public GameObject LampFixed;
            public GameObject MirrorRotatable;
            public GameObject MirrorFixed;
            public GameObject Prism;
            public GameObject ColourFilter;
            public GameObject ColourGlass;
            public GameObject CrystalSensor;
            public GameObject DreamDoor;
            public GameObject DriftingCloud;
            public GameObject OpaqueBlock;
            public GameObject Nell;
            public GameObject DreamStar;
            public GameObject Bed;
            public GameObject KillLine;
            public PooledEffect PooledEffect;
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static PrefabAssets CreateAllPrefabs(SleepwalkerTuning tuning, Material glowMat)
        {
            PrefabAssets p = new PrefabAssets();
            Sprite glowSprite = LoadSprite($"{ArtRoot}/Generated/vfx_glow_soft.png");
            Sprite ringSprite = LoadSprite($"{ArtRoot}/Props/ui_rotate_ring.png");

            // 1. Free Lamp
            {
                GameObject root = new GameObject("LampFree");
                root.layer = _opticLayer;
                SpriteRenderer baseSr = root.AddComponent<SpriteRenderer>();
                baseSr.sprite = LoadSprite($"{ArtRoot}/Props/spr_lamp_base_free.png");
                baseSr.sortingLayerName = "Optics";
                baseSr.sortingOrder = 0;

                GameObject ringGo = new GameObject("RotateRing");
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localScale = Vector3.one * 0.9f;
                SpriteRenderer ringSr = ringGo.AddComponent<SpriteRenderer>();
                ringSr.sprite = ringSprite;
                ringSr.sortingLayerName = "Optics";
                ringSr.sortingOrder = -1;
                ringSr.color = new Color(1f, 0.8235f, 0.4784f, 0.8f);

                GameObject headGo = new GameObject("Head");
                headGo.transform.SetParent(root.transform, false);
                headGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                SpriteRenderer headSr = headGo.AddComponent<SpriteRenderer>();
                headSr.sprite = LoadSprite($"{ArtRoot}/Props/spr_lamp_head.png");
                headSr.sortingLayerName = "Optics";
                headSr.sortingOrder = 2;

                GameObject glowGo = new GameObject("Glow");
                glowGo.transform.SetParent(headGo.transform, false);
                glowGo.transform.localPosition = new Vector3(0.32f, 0f, 0f);
                glowGo.transform.localScale = Vector3.one * 1.1f;
                SpriteRenderer glowSr = glowGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = glowSprite;
                glowSr.sharedMaterial = glowMat;
                glowSr.sortingLayerName = "Optics";
                glowSr.sortingOrder = 1;
                glowSr.color = new Color(1f, 0.96f, 0.85f, 0.55f);

                Lamp lamp = root.AddComponent<Lamp>();
                lamp.Configure(headGo.transform, 0.36f, glowSr);

                RotatableOptic rot = root.AddComponent<RotatableOptic>();
                rot.Configure(headGo.transform, ringSr, 0.9f, false, -180f, 180f, 0f);

                p.LampFree = SavePrefab(root, $"{PrefabRoot}/Optics/LampFree.prefab");
            }

            // 2. Fixed Lamp
            {
                GameObject root = new GameObject("LampFixed");
                root.layer = _opticLayer;
                SpriteRenderer baseSr = root.AddComponent<SpriteRenderer>();
                baseSr.sprite = LoadSprite($"{ArtRoot}/Props/spr_lamp_base_fixed.png");
                baseSr.sortingLayerName = "Optics";
                baseSr.sortingOrder = 0;

                GameObject headGo = new GameObject("Head");
                headGo.transform.SetParent(root.transform, false);
                headGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                SpriteRenderer headSr = headGo.AddComponent<SpriteRenderer>();
                headSr.sprite = LoadSprite($"{ArtRoot}/Props/spr_lamp_head.png");
                headSr.sortingLayerName = "Optics";
                headSr.sortingOrder = 2;

                GameObject glowGo = new GameObject("Glow");
                glowGo.transform.SetParent(headGo.transform, false);
                glowGo.transform.localPosition = new Vector3(0.32f, 0f, 0f);
                glowGo.transform.localScale = Vector3.one * 1.1f;
                SpriteRenderer glowSr = glowGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = glowSprite;
                glowSr.sharedMaterial = glowMat;
                glowSr.sortingLayerName = "Optics";
                glowSr.sortingOrder = 1;

                Lamp lamp = root.AddComponent<Lamp>();
                lamp.Configure(headGo.transform, 0.36f, glowSr);

                p.LampFixed = SavePrefab(root, $"{PrefabRoot}/Optics/LampFixed.prefab");
            }

            // 3. Mirror (Rotatable & Fixed)
            p.MirrorRotatable = CreateMirrorPrefab("MirrorRotatable", true, ringSprite);
            p.MirrorFixed = CreateMirrorPrefab("MirrorFixed", false, ringSprite);

            // 4. Prism
            {
                GameObject root = new GameObject("Prism");
                root.layer = _opticLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_prism.png");
                sr.sortingLayerName = "Optics";
                sr.sortingOrder = 1;
                CircleCollider2D col = root.AddComponent<CircleCollider2D>();
                col.radius = 0.42f;
                root.AddComponent<Prism>();
                p.Prism = SavePrefab(root, $"{PrefabRoot}/Optics/Prism.prefab");
            }

            // 5. Colour Filter
            {
                GameObject root = new GameObject("ColourFilter");
                root.layer = _opticLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_filter.png");
                sr.sortingLayerName = "Optics";
                sr.sortingOrder = 1;

                GameObject iconGo = new GameObject("ShapeIcon");
                iconGo.transform.SetParent(root.transform, false);
                iconGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                iconGo.transform.localScale = Vector3.one * 0.65f;
                SpriteRenderer iconSr = iconGo.AddComponent<SpriteRenderer>();
                iconSr.sprite = LoadSprite($"{ArtRoot}/Props/spr_shape_triangle.png");
                iconSr.sortingLayerName = "Optics";
                iconSr.sortingOrder = 2;

                BoxCollider2D col = root.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.32f, 0.85f);
                ColourFilter cf = root.AddComponent<ColourFilter>();
                cf.Configure(BeamColor.Ember, sr, iconSr, iconSr.sprite);
                p.ColourFilter = SavePrefab(root, $"{PrefabRoot}/Optics/ColourFilter.prefab");
            }

            // 6. Colour Glass
            {
                GameObject root = new GameObject("ColourGlass");
                root.layer = _worldLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_colour_glass.png");
                sr.sortingLayerName = "Optics";
                sr.sortingOrder = 1;

                GameObject iconGo = new GameObject("ShapeIcon");
                iconGo.transform.SetParent(root.transform, false);
                iconGo.transform.localScale = Vector3.one * 0.7f;
                SpriteRenderer iconSr = iconGo.AddComponent<SpriteRenderer>();
                iconSr.sprite = LoadSprite($"{ArtRoot}/Props/spr_shape_triangle.png");
                iconSr.sortingLayerName = "Optics";
                iconSr.sortingOrder = 2;

                BoxCollider2D col = root.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.45f, 1.95f);
                ColourGlass cg = root.AddComponent<ColourGlass>();
                cg.Configure(BeamColor.Ember, sr, iconSr, iconSr.sprite);
                p.ColourGlass = SavePrefab(root, $"{PrefabRoot}/Optics/ColourGlass.prefab");
            }

            // 7. Crystal Sensor
            {
                GameObject root = new GameObject("CrystalSensor");
                root.layer = _opticLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_crystal_sensor.png");
                sr.sortingLayerName = "Optics";
                sr.sortingOrder = 1;

                GameObject iconGo = new GameObject("ShapeIcon");
                iconGo.transform.SetParent(root.transform, false);
                iconGo.transform.localPosition = new Vector3(0f, -0.35f, 0f);
                iconGo.transform.localScale = Vector3.one * 0.55f;
                SpriteRenderer iconSr = iconGo.AddComponent<SpriteRenderer>();
                iconSr.sprite = LoadSprite($"{ArtRoot}/Props/spr_shape_square.png");
                iconSr.sortingLayerName = "Optics";
                iconSr.sortingOrder = 2;

                GameObject glowGo = new GameObject("Glow");
                glowGo.transform.SetParent(root.transform, false);
                glowGo.transform.localScale = Vector3.one * 1.4f;
                SpriteRenderer glowSr = glowGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = glowSprite;
                glowSr.sharedMaterial = glowMat;
                glowSr.sortingLayerName = "Optics";
                glowSr.sortingOrder = 0;

                CircleCollider2D col = root.AddComponent<CircleCollider2D>();
                col.radius = 0.45f;
                CrystalSensor cs = root.AddComponent<CrystalSensor>();
                cs.Configure(BeamColor.Sky, null, sr, iconSr, iconSr.sprite, glowSr);
                p.CrystalSensor = SavePrefab(root, $"{PrefabRoot}/Optics/CrystalSensor.prefab");
            }

            // 8. Dream Door
            {
                GameObject root = new GameObject("DreamDoor");
                root.layer = _worldLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_dream_door.png");
                sr.sortingLayerName = "Optics";
                sr.sortingOrder = 1;

                GameObject glowGo = new GameObject("Glow");
                glowGo.transform.SetParent(root.transform, false);
                glowGo.transform.localScale = new Vector3(1.2f, 1.8f, 1f);
                SpriteRenderer glowSr = glowGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = glowSprite;
                glowSr.sharedMaterial = glowMat;
                glowSr.sortingLayerName = "Optics";
                glowSr.sortingOrder = 0;

                BoxCollider2D col = root.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.7f, 1.95f);
                DreamDoor door = root.AddComponent<DreamDoor>();
                door.Configure(col, sr, glowSr);
                p.DreamDoor = SavePrefab(root, $"{PrefabRoot}/Optics/DreamDoor.prefab");
            }

            // 9. Drifting Cloud
            {
                GameObject root = new GameObject("DriftingCloud");
                root.layer = _opticLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_cloud.png");
                sr.sortingLayerName = "Optics";
                sr.sortingOrder = 2;
                BoxCollider2D col = root.AddComponent<BoxCollider2D>();
                col.size = new Vector2(1.75f, 0.75f);
                root.AddComponent<Blocker>();
                root.AddComponent<WaypointMover>();
                p.DriftingCloud = SavePrefab(root, $"{PrefabRoot}/Optics/DriftingCloud.prefab");
            }

            // 10. Opaque Block
            {
                GameObject root = new GameObject("OpaqueBlock");
                root.layer = _worldLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_lamp_base_fixed.png");
                sr.color = new Color(0.24f, 0.25f, 0.36f, 1f);
                sr.sortingLayerName = "Tiles";
                BoxCollider2D col = root.AddComponent<BoxCollider2D>();
                col.size = Vector2.one;
                root.AddComponent<Blocker>();
                p.OpaqueBlock = SavePrefab(root, $"{PrefabRoot}/Optics/OpaqueBlock.prefab");
            }

            // 11. Nell Sleepwalker
            {
                GameObject root = new GameObject("Nell");
                root.layer = _nellLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Nell/nell_idle_01.png");
                sr.sortingLayerName = "Sleepwalker";
                sr.sortingOrder = 0;

                SleepwalkerMotor motor = root.AddComponent<SleepwalkerMotor>();
                motor.SetTuning(tuning);

                SleepwalkerView view = root.AddComponent<SleepwalkerView>();
                view.Configure(
                    motor,
                    sr,
                    new[] { LoadSprite($"{ArtRoot}/Nell/nell_idle_01.png"), LoadSprite($"{ArtRoot}/Nell/nell_idle_02.png") },
                    new[]
                    {
                        LoadSprite($"{ArtRoot}/Nell/nell_walk_01.png"), LoadSprite($"{ArtRoot}/Nell/nell_walk_02.png"),
                        LoadSprite($"{ArtRoot}/Nell/nell_walk_03.png"), LoadSprite($"{ArtRoot}/Nell/nell_walk_04.png"),
                        LoadSprite($"{ArtRoot}/Nell/nell_walk_05.png"), LoadSprite($"{ArtRoot}/Nell/nell_walk_06.png")
                    },
                    LoadSprite($"{ArtRoot}/Nell/nell_turn.png"),
                    LoadSprite($"{ArtRoot}/Nell/nell_fall.png"),
                    LoadSprite($"{ArtRoot}/Nell/nell_bump.png"),
                    LoadSprite($"{ArtRoot}/Nell/nell_wake.png")
                );

                p.Nell = SavePrefab(root, $"{PrefabRoot}/Level/Nell.prefab");
            }

            // 12. DreamStar
            {
                GameObject root = new GameObject("DreamStar");
                root.layer = _triggersLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_dream_star.png");
                sr.sortingLayerName = "Optics";
                sr.sortingOrder = 2;

                GameObject glowGo = new GameObject("Glow");
                glowGo.transform.SetParent(root.transform, false);
                glowGo.transform.localScale = Vector3.one * 1.15f;
                SpriteRenderer glowSr = glowGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = glowSprite;
                glowSr.sharedMaterial = glowMat;
                glowSr.sortingLayerName = "Optics";
                glowSr.sortingOrder = 1;
                glowSr.color = new Color(1f, 0.8f, 0.32f, 0.5f);

                CircleCollider2D col = root.AddComponent<CircleCollider2D>();
                col.radius = 0.45f;
                col.isTrigger = true;
                root.AddComponent<DreamStar>();
                p.DreamStar = SavePrefab(root, $"{PrefabRoot}/Level/DreamStar.prefab");
            }

            // 13. Bed
            {
                GameObject root = new GameObject("Bed");
                root.layer = _triggersLayer;
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                Sprite emptyBed = LoadSprite($"{ArtRoot}/Props/spr_bed_empty.png");
                Sprite sleepBed = LoadSprite($"{ArtRoot}/Props/spr_bed_sleeping.png");
                sr.sprite = emptyBed;
                sr.sortingLayerName = "Optics";
                sr.sortingOrder = 0;

                GameObject glowGo = new GameObject("Glow");
                glowGo.transform.SetParent(root.transform, false);
                glowGo.transform.localPosition = new Vector3(0.65f, 0.4f, 0f);
                glowGo.transform.localScale = Vector3.one * 1.3f;
                SpriteRenderer glowSr = glowGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = glowSprite;
                glowSr.sharedMaterial = glowMat;
                glowSr.sortingLayerName = "Optics";
                glowSr.sortingOrder = -1;

                BoxCollider2D col = root.AddComponent<BoxCollider2D>();
                col.size = new Vector2(1.4f, 1.2f);
                col.isTrigger = true;
                Bed bed = root.AddComponent<Bed>();
                bed.Configure(emptyBed, sleepBed, glowSr);
                p.Bed = SavePrefab(root, $"{PrefabRoot}/Level/Bed.prefab");
            }

            // 14. KillLine
            {
                GameObject root = new GameObject("KillLine");
                root.layer = _triggersLayer;
                BoxCollider2D col = root.AddComponent<BoxCollider2D>();
                col.size = new Vector2(60f, 1.5f);
                col.isTrigger = true;
                root.AddComponent<KillLine>();
                p.KillLine = SavePrefab(root, $"{PrefabRoot}/Level/KillLine.prefab");
            }

            // 15. PooledEffect VFX
            {
                GameObject root = new GameObject("PooledEffect");
                SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{ArtRoot}/Props/vfx_sparkle.png");
                sr.sortingLayerName = "VFX";
                sr.sortingOrder = 5;
                PooledEffect fx = root.AddComponent<PooledEffect>();
                GameObject saved = SavePrefab(root, $"{PrefabRoot}/VFX/PooledEffect.prefab");
                p.PooledEffect = saved.GetComponent<PooledEffect>();
            }

            return p;
        }

        private static GameObject CreateMirrorPrefab(string name, bool rotatable, Sprite ringSprite)
        {
            GameObject root = new GameObject(name);
            root.layer = _opticLayer;
            SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite($"{ArtRoot}/Props/spr_mirror.png");
            sr.sortingLayerName = "Optics";
            sr.sortingOrder = 1;

            BoxCollider2D col = root.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.24f, 0.9f);
            root.AddComponent<Mirror>();

            if (rotatable)
            {
                GameObject ringGo = new GameObject("RotateRing");
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localScale = Vector3.one * 0.9f;
                SpriteRenderer ringSr = ringGo.AddComponent<SpriteRenderer>();
                ringSr.sprite = ringSprite;
                ringSr.sortingLayerName = "Optics";
                ringSr.sortingOrder = -1;
                ringSr.color = new Color(1f, 0.8235f, 0.4784f, 0.8f);

                RotatableOptic rot = root.AddComponent<RotatableOptic>();
                rot.Configure(root.transform, ringSr, 0.9f, false, -180f, 180f, 0f);
            }

            return SavePrefab(root, $"{PrefabRoot}/Optics/{name}.prefab");
        }

        private static GameObject SavePrefab(GameObject tempGo, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, path);
            UnityEngine.Object.DestroyImmediate(tempGo);
            return prefab;
        }

        private static LevelDefinition[] CreateLevelDefinitions()
        {
            AudioClip musBedroom = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioRoot}/Music/mus_bedroom.mp3");
            AudioClip musRooftops = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioRoot}/Music/mus_rooftops.mp3");
            AudioClip musDreamSky = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioRoot}/Music/mus_dreamsky.mp3");

            LevelDefinition[] defs = new LevelDefinition[10];
            defs[0] = MakeLevelDef(1, "First Light", LevelSetting.Bedroom, "L01", musBedroom, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 10f });
            defs[1] = MakeLevelDef(2, "Uphill Dreams", LevelSetting.Bedroom, "L02", musBedroom, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 20f },
                new HintSolutionEntry { opticName = "Lamp_02", solutionAngleDeg = 20f });
            defs[2] = MakeLevelDef(3, "Turn Around", LevelSetting.Bedroom, "L03", musBedroom, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 160f },
                new HintSolutionEntry { opticName = "Lamp_02", solutionAngleDeg = 170f });
            defs[3] = MakeLevelDef(4, "Mirror, Mirror", LevelSetting.Rooftops, "L04", musRooftops, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 0f },
                new HintSolutionEntry { opticName = "Mirror_01", solutionAngleDeg = 45f },
                new HintSolutionEntry { opticName = "Mirror_02", solutionAngleDeg = -35f });
            defs[4] = MakeLevelDef(5, "Night Shift", LevelSetting.Rooftops, "L05", musRooftops, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 0f, triggerWalkSeconds = 0f },
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 15f, triggerWalkSeconds = 5.0f });
            defs[5] = MakeLevelDef(6, "Split Dreams", LevelSetting.Rooftops, "L06", musRooftops, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = -20f });
            defs[6] = MakeLevelDef(7, "Colour Glass", LevelSetting.Rooftops, "L07", musRooftops, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 0f });
            defs[7] = MakeLevelDef(8, "Crystal Door", LevelSetting.DreamSky, "L08", musDreamSky, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 0f },
                new HintSolutionEntry { opticName = "Lamp_02", solutionAngleDeg = 0f });
            defs[8] = MakeLevelDef(9, "Drifting Cloud", LevelSetting.DreamSky, "L09", musDreamSky, false, 0, 0,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = 0f },
                new HintSolutionEntry { opticName = "Lamp_02", solutionAngleDeg = 0f });
            defs[9] = MakeLevelDef(10, "The Long Night", LevelSetting.DreamSky, "L10", musDreamSky, true, 0f, 16.5f,
                new HintSolutionEntry { opticName = "Lamp_01", solutionAngleDeg = -20f },
                new HintSolutionEntry { opticName = "Lamp_02", solutionAngleDeg = 0f },
                new HintSolutionEntry { opticName = "Mirror_02", solutionAngleDeg = 45f },
                new HintSolutionEntry { opticName = "Lamp_03", solutionAngleDeg = 0f });
            return defs;
        }

        private static LevelDefinition MakeLevelDef(
            int idx, string levelName, LevelSetting setting, string sceneName, AudioClip music,
            bool wide, float minX, float maxX, params HintSolutionEntry[] hints)
        {
            string path = $"{DataRoot}/Levels/Level_{idx:00}.asset";
            LevelDefinition def = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<LevelDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            def.levelIndex = idx;
            def.levelName = levelName;
            def.setting = setting;
            def.sceneName = sceneName;
            def.musicClip = music;
            def.isWideScrollingLevel = wide;
            def.minCameraX = minX;
            def.maxCameraX = maxX;
            def.hintSolutions = hints;
            EditorUtility.SetDirty(def);
            return def;
        }

        private static PrefabAssets LoadAllPrefabs()
        {
            return new PrefabAssets
            {
                LampFree = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/LampFree.prefab"),
                LampFixed = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/LampFixed.prefab"),
                MirrorRotatable = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/MirrorRotatable.prefab"),
                MirrorFixed = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/MirrorFixed.prefab"),
                Prism = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/Prism.prefab"),
                ColourFilter = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/ColourFilter.prefab"),
                ColourGlass = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/ColourGlass.prefab"),
                CrystalSensor = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/CrystalSensor.prefab"),
                DreamDoor = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/DreamDoor.prefab"),
                DriftingCloud = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/DriftingCloud.prefab"),
                OpaqueBlock = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Optics/OpaqueBlock.prefab"),
                Nell = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Level/Nell.prefab"),
                DreamStar = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Level/DreamStar.prefab"),
                Bed = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Level/Bed.prefab"),
                KillLine = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Level/KillLine.prefab"),
                PooledEffect = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/VFX/PooledEffect.prefab")?.GetComponent<PooledEffect>(),
            };
        }

        // =========================================================================
        // CORE, TITLE, LEVEL MAP SCENES
        // =========================================================================
        private static void BuildCoreScene()
        {
            Material beamMat = AssetDatabase.LoadAssetAtPath<Material>($"{ArtRoot}/Generated/BeamAdditive.mat");
            PrefabAssets prefabs = LoadAllPrefabs();
            LevelDefinition[] levelDefs = new LevelDefinition[10];
            for (int i = 0; i < 10; i++)
            {
                levelDefs[i] = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"{DataRoot}/Levels/Level_{i + 1:00}.asset");
            }
            EventAssets events = CreateEventAssets();
            TMP_FontAsset headingFont;
            TMP_FontAsset bodyFont;
            CreateTmpFonts(out headingFont, out bodyFont);
            UITheme theme = CreateThemeAsset();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // EventSystem
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Main Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.backgroundColor = theme.nightNavy;
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraAspectFitter>();

            // BeamSystem + MeshRenderer + ColliderPool
            GameObject beamSysGo = new GameObject("BeamSystem");
            BeamSystem beamSys = beamSysGo.AddComponent<BeamSystem>();
            GameObject meshGo = new GameObject("BeamMesh");
            meshGo.transform.SetParent(beamSysGo.transform, false);
            meshGo.AddComponent<MeshFilter>();
            meshGo.AddComponent<MeshRenderer>();
            BeamMeshRenderer bmr = meshGo.AddComponent<BeamMeshRenderer>();
            bmr.Configure(beamMat, 0.14f);
            GameObject colPoolGo = new GameObject("BeamColliderPool");
            colPoolGo.transform.SetParent(beamSysGo.transform, false);
            colPoolGo.AddComponent<BeamColliderPool>();

            // Input Router
            GameObject inputGo = new GameObject("TouchInputRouter");
            inputGo.AddComponent<TouchInputRouter>();

            // VFX Effect Pool
            GameObject vfxGo = new GameObject("EffectPool");
            EffectPool effectPool = vfxGo.AddComponent<EffectPool>();
            effectPool.Initialize(prefabs.PooledEffect, 24, 64);

            // Feedback Controller
            GameObject fbGo = new GameObject("FeedbackController");
            FeedbackController fb = fbGo.AddComponent<FeedbackController>();
            fb.Configure(
                LoadAudio($"{AudioRoot}/SFX/sfx_grab.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_tick.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_chime_white.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_chime_ember.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_chime_leaf.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_chime_sky.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_door_open.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_dream_start.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_step_light.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_star.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_bump.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_wake.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_win.mp3"),
                LoadAudio($"{AudioRoot}/SFX/sfx_ui_tap.mp3"),
                LoadSprite($"{ArtRoot}/Props/vfx_sparkle.png"),
                LoadSprite($"{ArtRoot}/Props/vfx_mote.png"),
                LoadSprite($"{ArtRoot}/Props/vfx_zzz.png"),
                effectPool);

            // GameStateMachine
            GameObject gsmGo = new GameObject("GameStateMachine");
            GameStateMachine gsm = gsmGo.AddComponent<GameStateMachine>();
            gsm.Configure(
                levelDefs,
                LoadAudio($"{AudioRoot}/Music/mus_title.mp3"),
                LoadAudio($"{AudioRoot}/Music/mus_bedroom.mp3"),
                LoadAudio($"{AudioRoot}/Music/mus_rooftops.mp3"),
                LoadAudio($"{AudioRoot}/Music/mus_dreamsky.mp3"),
                events.StateChanged, events.StarsChanged, events.HintsChanged,
                events.SteepSlope, events.FirstRotated, events.FadeOut, events.FadeIn);

            // 3 Canvases
            Sprite roundBtnSpr = LoadSprite($"{ArtRoot}/UI/ui_button_round.png");
            Sprite pillBtnSpr = LoadSprite($"{ArtRoot}/UI/ui_button_pill.png");
            Sprite panelSpr = LoadSprite($"{ArtRoot}/UI/ui_panel.png");
            Sprite starFullSpr = LoadSprite($"{ArtRoot}/UI/ui_icon_star_full.png");
            Sprite starEmptySpr = LoadSprite($"{ArtRoot}/UI/ui_icon_star_empty.png");

            // 1) StaticHUDCanvas
            Canvas staticHud = CreateCanvas("StaticHUDCanvas", 10);
            RectTransform staticSafe = CreateSafeRoot(staticHud.transform);
            Button pauseBtn = CreateRoundIconButton("Btn_Pause", staticSafe, roundBtnSpr, LoadSprite($"{ArtRoot}/UI/ui_icon_pause.png"), new Vector2(124, 124));
            RectTransform pauseRect = pauseBtn.GetComponent<RectTransform>();

            GameObject titleBannerGo = new GameObject("LevelTitleBanner", typeof(RectTransform), typeof(CanvasGroup));
            titleBannerGo.transform.SetParent(staticSafe, false);
            RectTransform tbRt = titleBannerGo.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0.5f, 1f);
            tbRt.anchorMax = new Vector2(0.5f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(0f, -36f);
            tbRt.sizeDelta = new Vector2(600f, 80f);
            TMP_Text levelTitleTxt = CreateTmpText("TitleText", tbRt, headingFont, 48, theme.moonlight, TextAlignmentOptions.Center);

            // 2) DynamicHUDCanvas
            Canvas dynamicHud = CreateCanvas("DynamicHUDCanvas", 11);
            RectTransform dynSafe = CreateSafeRoot(dynamicHud.transform);

            GameObject topRightGo = new GameObject("TopRightGroup", typeof(RectTransform));
            topRightGo.transform.SetParent(dynSafe, false);
            RectTransform topRightRt = topRightGo.GetComponent<RectTransform>();
            topRightRt.sizeDelta = new Vector2(390f, 124f);

            Image[] hudStars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject sGo = new GameObject($"StarSlot_{i}", typeof(RectTransform), typeof(Image));
                sGo.transform.SetParent(topRightRt, false);
                RectTransform sRt = sGo.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 0.5f);
                sRt.anchorMax = new Vector2(0f, 0.5f);
                sRt.sizeDelta = new Vector2(72f, 72f);
                sRt.anchoredPosition = new Vector2(40f + i * 78f, 0f);
                Image img = sGo.GetComponent<Image>();
                img.sprite = starEmptySpr;
                img.raycastTarget = false;
                hudStars[i] = img;
            }

            Button hintBtn = CreateRoundIconButton("Btn_Hint", topRightRt, roundBtnSpr, LoadSprite($"{ArtRoot}/UI/ui_icon_hint.png"), new Vector2(124, 124));
            RectTransform hintRt = hintBtn.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(1f, 0.5f);
            hintRt.anchorMax = new Vector2(1f, 0.5f);
            hintRt.pivot = new Vector2(1f, 0.5f);
            hintRt.anchoredPosition = Vector2.zero;
            TMP_Text hintCountTxt = CreateTmpText("HintCount", hintRt, headingFont, 34, theme.lampGold, TextAlignmentOptions.BottomRight);
            hintCountTxt.rectTransform.anchoredPosition = new Vector2(-12f, 8f);

            Button actionBtn = CreateRoundIconButton("Btn_DreamRewind", dynSafe, roundBtnSpr, LoadSprite($"{ArtRoot}/UI/ui_icon_dream.png"), new Vector2(148, 148));
            RectTransform actionRt = actionBtn.GetComponent<RectTransform>();
            Image actionIcon = actionBtn.transform.Find("Icon").GetComponent<Image>();

            // Onboarding hand & tooltip
            GameObject handGo = new GameObject("OnboardingHand", typeof(RectTransform), typeof(Image));
            handGo.transform.SetParent(dynSafe, false);
            RectTransform handRt = handGo.GetComponent<RectTransform>();
            handRt.sizeDelta = new Vector2(96f, 96f);
            Image handImg = handGo.GetComponent<Image>();
            handImg.sprite = LoadSprite($"{ArtRoot}/UI/ui_icon_hand.png");
            handImg.raycastTarget = false;
            handGo.SetActive(false);

            GameObject tipGo = new GameObject("TooltipBubble", typeof(RectTransform), typeof(Image));
            tipGo.transform.SetParent(dynSafe, false);
            RectTransform tipRt = tipGo.GetComponent<RectTransform>();
            tipRt.anchorMin = new Vector2(0.5f, 1f);
            tipRt.anchorMax = new Vector2(0.5f, 1f);
            tipRt.pivot = new Vector2(0.5f, 1f);
            tipRt.anchoredPosition = new Vector2(0f, -120f);
            tipRt.sizeDelta = new Vector2(900f, 96f);
            Image tipBg = tipGo.GetComponent<Image>();
            tipBg.sprite = panelSpr;
            tipBg.type = Image.Type.Sliced;
            tipBg.raycastTarget = false;
            TMP_Text tipTxt = CreateTmpText("TooltipText", tipRt, bodyFont, 34, theme.moonlight, TextAlignmentOptions.Center);
            tipGo.SetActive(false);

            // Fade & Fail Tint overlays
            Image failTint = CreateFullScreenOverlay("FailBlueTint", dynSafe, new Color(0.36f, 0.72f, 1f, 0f));
            Image fadeOverlay = CreateFullScreenOverlay("FadeOverlay", dynSafe, new Color(theme.nightNavy.r, theme.nightNavy.g, theme.nightNavy.b, 0f));

            GameplayHudController hudCtrl = staticHud.gameObject.AddComponent<GameplayHudController>();
            hudCtrl.Configure(
                staticHud, dynamicHud,
                pauseRect, topRightRt, actionRt,
                hudStars, starFullSpr, starEmptySpr,
                hintCountTxt, hintBtn, actionBtn, actionIcon,
                LoadSprite($"{ArtRoot}/UI/ui_icon_dream.png"),
                LoadSprite($"{ArtRoot}/UI/ui_icon_rewind.png"),
                pauseBtn, levelTitleTxt, titleBannerGo.GetComponent<CanvasGroup>(),
                handRt, tipGo, tipTxt, fadeOverlay, failTint,
                events.StateChanged, events.StarsChanged, events.HintsChanged,
                events.SteepSlope, events.FirstRotated, events.FadeOut, events.FadeIn);

            // 3) MenuCanvas (Pause, Settings, Win, Fail, Complete)
            Canvas menuCanvas = CreateCanvas("MenuCanvas", 20);
            RectTransform menuSafe = CreateSafeRoot(menuCanvas.transform);
            Image dimBg = CreateFullScreenOverlay("DimBackdrop", menuCanvas.transform, new Color(0.04f, 0.06f, 0.14f, 0.6f));
            dimBg.transform.SetAsFirstSibling();

            // Pause Panel
            GameObject pausePanel = CreatePanel("PausePanel", menuSafe, panelSpr, new Vector2(620f, 680f));
            CreateTmpText("Title", pausePanel.transform, headingFont, 54, theme.moonlight, TextAlignmentOptions.Top).rectTransform.anchoredPosition = new Vector2(0, -40);
            pausePanel.transform.Find("Title").GetComponent<TMP_Text>().text = "Paused";
            Button resumeBtn = CreatePillButton("Btn_Resume", pausePanel.transform, pillBtnSpr, headingFont, "Resume", new Vector2(0, 110), theme.nightNavy);
            Button restartBtn = CreatePillButton("Btn_Restart", pausePanel.transform, pillBtnSpr, headingFont, "Restart", new Vector2(0, -10), theme.nightNavy);
            Button pauseSettingsBtn = CreatePillButton("Btn_Settings", pausePanel.transform, pillBtnSpr, headingFont, "Settings", new Vector2(0, -130), theme.nightNavy);
            Button pauseMapBtn = CreatePillButton("Btn_LevelMap", pausePanel.transform, pillBtnSpr, headingFont, "Level Map", new Vector2(0, -250), theme.nightNavy);

            // Settings Panel
            GameObject settingsPanel = CreatePanel("SettingsPanel", menuSafe, panelSpr, new Vector2(760f, 820f));
            TMP_Text setTitle = CreateTmpText("Title", settingsPanel.transform, headingFont, 52, theme.moonlight, TextAlignmentOptions.Top);
            setTitle.rectTransform.anchoredPosition = new Vector2(0, -32);
            setTitle.text = "Settings";
            Toggle musicT = CreateSettingsToggle("Music", settingsPanel.transform, bodyFont, panelSpr, theme, new Vector2(0, 210));
            Toggle sfxT = CreateSettingsToggle("Sound Effects", settingsPanel.transform, bodyFont, panelSpr, theme, new Vector2(0, 130));
            Toggle hapticsT = CreateSettingsToggle("Haptics", settingsPanel.transform, bodyFont, panelSpr, theme, new Vector2(0, 50));
            Toggle snapT = CreateSettingsToggle("5\u00b0 Angle Snap", settingsPanel.transform, bodyFont, panelSpr, theme, new Vector2(0, -30));
            Toggle leftT = CreateSettingsToggle("Left-Handed Layout", settingsPanel.transform, bodyFont, panelSpr, theme, new Vector2(0, -110));
            Toggle batteryT = CreateSettingsToggle("Battery Saver (30 fps)", settingsPanel.transform, bodyFont, panelSpr, theme, new Vector2(0, -190));
            Toggle motionT = CreateSettingsToggle("Reduce Motion", settingsPanel.transform, bodyFont, panelSpr, theme, new Vector2(0, -270));
            Button settingsCloseBtn = CreatePillButton("Btn_Close", settingsPanel.transform, pillBtnSpr, headingFont, "Done", new Vector2(0, -350), theme.nightNavy);

            // Win Panel
            GameObject winPanel = CreatePanel("WinPanel", menuSafe, panelSpr, new Vector2(820f, 760f));
            TMP_Text winTitle = CreateTmpText("Title", winPanel.transform, headingFont, 54, theme.lampGold, TextAlignmentOptions.Top);
            winTitle.rectTransform.anchoredPosition = new Vector2(0, -30);
            winTitle.text = "Sweet Dreams!";
            Image winArt = CreateUiImage("WinArt", winPanel.transform, LoadSprite($"{ArtRoot}/UI/ui_win_art.png"), new Vector2(540f, 270f), new Vector2(0, 80));
            Image[] winStars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                winStars[i] = CreateUiImage($"WinStar_{i}", winPanel.transform, starEmptySpr, new Vector2(96f, 96f), new Vector2((i - 1) * 120f, -100f));
            }
            Button winNextBtn = CreatePillButton("Btn_Next", winPanel.transform, pillBtnSpr, headingFont, "Next Level", new Vector2(0, -220), theme.nightNavy);
            Button winReplayBtn = CreateRoundIconButton("Btn_Replay", winPanel.transform, roundBtnSpr, LoadSprite($"{ArtRoot}/UI/ui_icon_restart.png"), new Vector2(120, 120));
            winReplayBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-240, -220);
            Button winMapBtn = CreateRoundIconButton("Btn_Map", winPanel.transform, roundBtnSpr, LoadSprite($"{ArtRoot}/UI/ui_icon_home.png"), new Vector2(120, 120));
            winMapBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(240, -220);

            // Fail Card (small card bottom-center keeping level visible)
            GameObject failCard = CreatePanel("FailCard", menuSafe, panelSpr, new Vector2(560f, 340f));
            failCard.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -240);
            CreateUiImage("FailArt", failCard.transform, LoadSprite($"{ArtRoot}/UI/ui_fail_art.png"), new Vector2(150, 150), new Vector2(-170, 20));
            TMP_Text failTxt = CreateTmpText("FailTitle", failCard.transform, headingFont, 44, theme.wakeRed, TextAlignmentOptions.Center);
            failTxt.rectTransform.anchoredPosition = new Vector2(75, 55);
            failTxt.rectTransform.sizeDelta = new Vector2(320, 80);
            failTxt.text = "She woke up!";
            Button failTryBtn = CreatePillButton("Btn_TryAgain", failCard.transform, pillBtnSpr, headingFont, "Try Again", new Vector2(75, -55), theme.nightNavy);

            // Complete Panel (after Level 10)
            GameObject completePanel = CreatePanel("CompletePanel", menuSafe, panelSpr, new Vector2(880f, 760f));
            TMP_Text compTitle = CreateTmpText("Title", completePanel.transform, headingFont, 56, theme.lampGold, TextAlignmentOptions.Top);
            compTitle.rectTransform.anchoredPosition = new Vector2(0, -30);
            compTitle.text = "Sweet Dreams, Nell";
            CreateUiImage("CompleteArt", completePanel.transform, LoadSprite($"{ArtRoot}/UI/ui_complete_art.png"), new Vector2(600, 300), new Vector2(0, 60));
            TMP_Text compStarsTxt = CreateTmpText("TotalStars", completePanel.transform, headingFont, 48, theme.starGold, TextAlignmentOptions.Center);
            compStarsTxt.rectTransform.anchoredPosition = new Vector2(0, -145);
            compStarsTxt.text = "30 / 30";
            Button compMapBtn = CreatePillButton("Btn_CompleteMap", completePanel.transform, pillBtnSpr, headingFont, "Level Map", new Vector2(0, -260), theme.nightNavy);

            MenuOverlayController menuCtrl = menuCanvas.gameObject.AddComponent<MenuOverlayController>();
            menuCtrl.Configure(
                menuCanvas, dimBg,
                pausePanel, settingsPanel, winPanel, failCard, completePanel,
                resumeBtn, restartBtn, pauseMapBtn, pauseSettingsBtn,
                musicT, sfxT, hapticsT, snapT, leftT, batteryT, motionT, settingsCloseBtn,
                winStars, starFullSpr, starEmptySpr, winNextBtn, winReplayBtn, winMapBtn,
                failTryBtn, compStarsTxt, compMapBtn, events.StateChanged);

            EditorSceneManager.SaveScene(scene, $"{SceneRoot}/Core.unity");
        }

        private static void BuildTitleScene()
        {
            TMP_FontAsset headingFont;
            TMP_FontAsset bodyFont;
            CreateTmpFonts(out headingFont, out bodyFont);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Canvas canvas = CreateCanvas("TitleCanvas", 5);

            Image bg = CreateUiImage("TitleArt", canvas.transform, LoadSprite($"{ArtRoot}/UI/ui_title_art.png"), Vector2.zero, Vector2.zero);
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = Vector2.zero;
            bg.rectTransform.offsetMax = Vector2.zero;
            bg.preserveAspect = false;

            RectTransform safe = CreateSafeRoot(canvas.transform);
            CreateUiImage("Emblem", safe, LoadSprite($"{ArtRoot}/UI/ui_logo_emblem.png"), new Vector2(220, 220), new Vector2(-460, 210));
            TMP_Text logoTxt = CreateTmpText("LogoTitle", safe, headingFont, 86, new Color(0.9098f, 0.9020f, 1f, 1f), TextAlignmentOptions.Center);
            logoTxt.rectTransform.anchoredPosition = new Vector2(-460, 20);
            logoTxt.rectTransform.sizeDelta = new Vector2(720, 140);
            logoTxt.text = "Lumen Bridge";

            Button startBtn = CreatePillButton("Btn_Start", safe, LoadSprite($"{ArtRoot}/UI/ui_button_pill.png"), headingFont, "Tap to Start", new Vector2(-460, -160), new Color(0.0784f, 0.1059f, 0.2275f, 1f));
            startBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(420, 128);

            TitleScreenController ctrl = canvas.gameObject.AddComponent<TitleScreenController>();
            ctrl.Configure(startBtn);

            EditorSceneManager.SaveScene(scene, $"{SceneRoot}/Title.unity");
        }

        private static void BuildLevelMapScene()
        {
            TMP_FontAsset headingFont;
            TMP_FontAsset bodyFont;
            CreateTmpFonts(out headingFont, out bodyFont);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Canvas canvas = CreateCanvas("LevelMapCanvas", 5);

            Image bg = CreateUiImage("MapBg", canvas.transform, LoadSprite($"{ArtRoot}/Backgrounds/bg_levelmap.png"), Vector2.zero, Vector2.zero);
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = Vector2.zero;
            bg.rectTransform.offsetMax = Vector2.zero;

            RectTransform safe = CreateSafeRoot(canvas.transform);

            TMP_Text starsTotal = CreateTmpText("TotalStarsText", safe, headingFont, 46, new Color(1f, 0.7882f, 0.302f, 1f), TextAlignmentOptions.Left);
            starsTotal.rectTransform.anchorMin = new Vector2(0f, 1f);
            starsTotal.rectTransform.anchorMax = new Vector2(0f, 1f);
            starsTotal.rectTransform.pivot = new Vector2(0f, 1f);
            starsTotal.rectTransform.anchoredPosition = new Vector2(48f, -40f);
            starsTotal.rectTransform.sizeDelta = new Vector2(280f, 70f);
            starsTotal.text = "0 / 30";

            Button settingsBtn = CreateRoundIconButton("Btn_Settings", safe, LoadSprite($"{ArtRoot}/UI/ui_button_round.png"), LoadSprite($"{ArtRoot}/UI/ui_icon_settings.png"), new Vector2(124, 124));
            RectTransform setRt = settingsBtn.GetComponent<RectTransform>();
            setRt.anchorMin = new Vector2(1f, 1f);
            setRt.anchorMax = new Vector2(1f, 1f);
            setRt.pivot = new Vector2(1f, 1f);
            setRt.anchoredPosition = new Vector2(-40f, -36f);

            Sprite nodeSpr = LoadSprite($"{ArtRoot}/UI/ui_level_node.png");
            Sprite lockSpr = LoadSprite($"{ArtRoot}/UI/ui_icon_lock.png");
            Sprite starFull = LoadSprite($"{ArtRoot}/UI/ui_icon_star_full.png");
            Sprite starEmpty = LoadSprite($"{ArtRoot}/UI/ui_icon_star_empty.png");

            LevelNodeRefs[] nodes = new LevelNodeRefs[10];
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                float x = Mathf.Lerp(-740f, 740f, t);
                float y = Mathf.Lerp(-230f, 220f, t) + Mathf.Sin(t * Mathf.PI * 2f) * 110f;

                GameObject nGo = new GameObject($"LevelNode_{i + 1}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonFeedback));
                nGo.transform.SetParent(safe, false);
                RectTransform nRt = nGo.GetComponent<RectTransform>();
                nRt.sizeDelta = new Vector2(128f, 128f);
                nRt.anchoredPosition = new Vector2(x, y);

                Image disc = nGo.GetComponent<Image>();
                disc.sprite = nodeSpr;

                TMP_Text numTxt = CreateTmpText("Num", nRt, headingFont, 44, new Color(0.0784f, 0.1059f, 0.2275f, 1f), TextAlignmentOptions.Center);
                numTxt.text = (i + 1).ToString();

                Image lockImg = CreateUiImage("Lock", nRt, lockSpr, new Vector2(60, 60), Vector2.zero);
                lockImg.enabled = false;

                Image[] sIcons = new Image[3];
                for (int s = 0; s < 3; s++)
                {
                    sIcons[s] = CreateUiImage($"Star_{s}", nRt, starEmpty, new Vector2(32, 32), new Vector2((s - 1) * 34f, -78f));
                }

                nodes[i] = new LevelNodeRefs
                {
                    levelIndex = i + 1,
                    button = nGo.GetComponent<Button>(),
                    nodeDisc = disc,
                    lockIcon = lockImg,
                    numberText = numTxt,
                    starIcons = sIcons
                };
            }

            LevelMapController mapCtrl = canvas.gameObject.AddComponent<LevelMapController>();
            mapCtrl.Configure(nodes, starsTotal, settingsBtn, starFull, starEmpty);

            EditorSceneManager.SaveScene(scene, $"{SceneRoot}/LevelMap.unity");
        }

        // =========================================================================
        // HANDCRAFTED 10 LEVEL SCENES (L01 .. L10)
        // =========================================================================
        private static void BuildAllTenLevelScenes()
        {
            for (int i = 1; i <= 10; i++)
            {
                BuildLevelScene(i);
            }
        }

        private static void BuildLevelScene(int levelNum)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelDefinition def = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"{DataRoot}/Levels/Level_{levelNum:00}.asset");
            PrefabAssets p = LoadAllPrefabs();

            GameObject rootGo = new GameObject("LevelRoot");
            LevelRoot levelRoot = rootGo.AddComponent<LevelRoot>();

            // Background sprite (single opaque layer, no parallax)
            string bgPath = def.setting == LevelSetting.Bedroom
                ? $"{ArtRoot}/Backgrounds/bg_bedroom.png"
                : (def.setting == LevelSetting.Rooftops ? $"{ArtRoot}/Backgrounds/bg_rooftops.png" : $"{ArtRoot}/Backgrounds/bg_dreamsky.png");
            Sprite bgSpr = LoadSprite(bgPath);
            string tilePath = def.setting == LevelSetting.Bedroom
                ? $"{ArtRoot}/Tiles/RuleTile_Bedroom.asset"
                : (def.setting == LevelSetting.Rooftops ? $"{ArtRoot}/Tiles/RuleTile_Rooftops.asset" : $"{ArtRoot}/Tiles/RuleTile_DreamSky.asset");
            RuleTile tileAsset = AssetDatabase.LoadAssetAtPath<RuleTile>(tilePath);

            int bgCount = def.isWideScrollingLevel ? 2 : 1;
            for (int b = 0; b < bgCount; b++)
            {
                GameObject bgGo = new GameObject($"Background_{b}");
                bgGo.transform.SetParent(rootGo.transform, false);
                bgGo.transform.position = new Vector3(b * 18f, 0f, 5f);
                bgGo.transform.localScale = new Vector3(1.25f, 1.35f, 1f);
                SpriteRenderer bgSr = bgGo.AddComponent<SpriteRenderer>();
                bgSr.sprite = bgSpr;
                bgSr.sortingLayerName = "Background";
                bgSr.sortingOrder = -10;
            }

            // Tilemap + CompositeCollider2D (Polygons mode)
            GameObject gridGo = new GameObject("LevelGrid");
            gridGo.transform.SetParent(rootGo.transform, false);
            gridGo.AddComponent<Grid>();

            GameObject tmGo = new GameObject("TerrainTilemap");
            tmGo.transform.SetParent(gridGo.transform, false);
            tmGo.layer = _worldLayer;
            Tilemap tilemap = tmGo.AddComponent<Tilemap>();
            TilemapRenderer tmr = tmGo.AddComponent<TilemapRenderer>();
            tmr.sortingLayerName = "Tiles";
            tmr.mode = TilemapRenderer.Mode.Chunk;
            Rigidbody2D tmRb = tmGo.AddComponent<Rigidbody2D>();
            tmRb.bodyType = RigidbodyType2D.Static;
            TilemapCollider2D tmCol = tmGo.AddComponent<TilemapCollider2D>();
            tmCol.compositeOperation = Collider2D.CompositeOperation.Merge;
            CompositeCollider2D comp = tmGo.AddComponent<CompositeCollider2D>();
            comp.geometryType = CompositeCollider2D.GeometryType.Polygons;
            comp.generationType = CompositeCollider2D.GenerationType.Synchronous;

            // KillLine below level
            GameObject kill = (GameObject)PrefabUtility.InstantiatePrefab(p.KillLine, rootGo.transform);
            kill.transform.position = new Vector3(def.isWideScrollingLevel ? 8.5f : 0f, -5.6f, 0f);
            if (def.isWideScrollingLevel)
            {
                kill.transform.localScale = new Vector3(2f, 1f, 1f);
            }

            Transform spawnTransform = new GameObject("NellSpawn").transform;
            spawnTransform.SetParent(rootGo.transform, false);

            Bed goalBed = null;
            List<DreamStar> stars = new List<DreamStar>(3);

            switch (levelNum)
            {
                case 1:
                    // L01: First Light (Bedroom) - 1 free lamp bridging a 6u gap
                    PaintRect(tilemap, tileAsset, -8, -4, -3, -2); // top at y = -1.0
                    PaintRect(tilemap, tileAsset, 3, -4, 7, -2);   // top at y = -1.0
                    spawnTransform.position = new Vector3(-6.2f, -1.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(5.8f, -1.0f, 0f));
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(-2.8f, -1.02f, 0f), true, -55f);
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(-0.3f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(1.1f, -0.20f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(2.4f, 0.05f, 0f)));
                    break;

                case 2:
                    // L02: Uphill Dreams (Bedroom) - 2 free lamps, slopes >40 turn her back
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -3); // top y = -2.0
                    PaintRect(tilemap, tileAsset, -1, -5, 1, -2);  // mid top y = -1.0
                    PaintRect(tilemap, tileAsset, 4, -5, 7, -1);   // right top y = 0.0
                    spawnTransform.position = new Vector3(-6.2f, -2.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(5.8f, 0.0f, 0f));
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(-3.4f, -2.12f, 0f), true, 55f);
                    SpawnLamp(p, rootGo.transform, "Lamp_02", new Vector3(1.6f, -1.12f, 0f), true, -45f);
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(-2.0f, -0.95f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(2.8f, -0.25f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(3.6f, 0.20f, 0f)));
                    break;

                case 3:
                    // L03: Turn Around (Bedroom) - 2 free lamps, 1 fixed lamp, wall turns her back
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -4); // low left top y = -3.0
                    PaintRect(tilemap, tileAsset, 2, -5, 5, -2);   // mid shelf top y = -1.0
                    PaintRect(tilemap, tileAsset, 6, -5, 7, 3);    // tall right wall up to y = +4.0
                    PaintRect(tilemap, tileAsset, -8, 0, -5, 0);   // upper left ledge top y = +1.0, right edge x = -4.0
                    spawnTransform.position = new Vector3(-6.2f, -3.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(-6.5f, 1.0f, 0f));
                    SpawnLamp(p, rootGo.transform, "Lamp_Fixed", new Vector3(-3.8f, -3.02f, 0f), false, 20f);
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(2.2f, -1.10f, 0f), true, -60f);
                    GameObject stopBlk = (GameObject)PrefabUtility.InstantiatePrefab(p.OpaqueBlock, rootGo.transform);
                    stopBlk.name = "OpaqueStop";
                    stopBlk.transform.position = new Vector3(-2.5f, 0.1f, 0f);
                    SpawnLamp(p, rootGo.transform, "Lamp_02", new Vector3(-1.6f, 0.56f, 0f), true, 75f);
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(4.5f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(0.5f, 0.10f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(-2.6f, 1.35f, 0f)));
                    break;

                case 4:
                    // L04: Mirror, Mirror (Rooftops) - 1 lamp on a chimney, 2 enlarged mirrors.
                    // Lamp 0 -> Mirror_01 45 (down) -> Mirror_02 -35 sends a 20 deg ramp back over the gap; Nell drops
                    // onto it and climbs to the right roof. The short lamp-to-mirror distance, 1.4x mirrors and the
                    // ramp (instead of an exactly level bridge) give every optic a >= 6 deg window (GDD rule).
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -3); // left top y = -2.0
                    PaintRect(tilemap, tileAsset, 4, -5, 7, -3);   // right top y = -2.0
                    PaintRect(tilemap, tileAsset, 1, 0, 2, 1);     // chimney y in [0, +2], the lamp stands on it
                    spawnTransform.position = new Vector3(-6.0f, -2.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(5.8f, -2.0f, 0f));
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(2.0f, 2.02f, 0f), true, -60f);
                    SpawnMirror(p, rootGo.transform, "Mirror_01", new Vector3(5.0f, 2.10f, 0f), true, 0f);
                    SpawnMirror(p, rootGo.transform, "Mirror_02", new Vector3(4.8f, -0.7f, 0f), true, 30f);
                    rootGo.transform.Find("Mirror_01").localScale = new Vector3(1.4f, 1.4f, 1f);
                    rootGo.transform.Find("Mirror_02").localScale = new Vector3(1.4f, 1.4f, 1f);
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(-1.0f, -1.95f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(1.2f, -1.15f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(3.0f, -0.5f, 0f)));
                    break;

                case 5:
                    // L05: Night Shift (Rooftops) - 1 lamp, 1 fixed mirror (mid-walk swap required)
                    // 0 deg: bridge over Gap 1; it ends at the raised right roof's wall, so it cannot finish the level.
                    // 15 deg (swap while on the mid roof, ~4-6 s): hits the high mirror, which reflects a 35 deg
                    // ramp down onto the mid roof; Nell climbs it and drops onto the right roof. Works 11-17 deg.
                    // The floating chimney stops her walking up the 15 deg shot straight from the start.
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -2); // left top y = -1.0
                    PaintRect(tilemap, tileAsset, -1, -5, 1, -2);  // mid top y = -1.0
                    PaintRect(tilemap, tileAsset, 4, -5, 7, -1);   // right top y = 0.0
                    spawnTransform.position = new Vector3(-6.0f, -1.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(5.8f, 0.0f, 0f));
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(-3.4f, -1.02f, 0f), true, -65f);
                    SpawnMirror(p, rootGo.transform, "Mirror_01", new Vector3(4.5f, 1.17f, 0f), false, 25f);
                    rootGo.transform.Find("Mirror_01").localScale = new Vector3(1.3f, 1.3f, 1f);
                    GameObject chimney5 = (GameObject)PrefabUtility.InstantiatePrefab(p.OpaqueBlock, rootGo.transform);
                    chimney5.name = "FloatingChimney";
                    chimney5.transform.position = new Vector3(0.5f, 0.95f, 0f);
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(-2.0f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(0.4f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(3.0f, 0.9f, 0f)));
                    break;

                case 6:
                    // L06: Split Dreams (Rooftops) - 1 lamp, 1 prism, 1 mirror
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -1); // left top y = 0.0
                    PaintRect(tilemap, tileAsset, 4, -5, 7, -1);   // right top y = 0.0
                    spawnTransform.position = new Vector3(-6.2f, 0.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(5.8f, 0.0f, 0f));
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(-3.8f, 0.32f, 0f), true, -55f);
                    SpawnPrism(p, rootGo.transform, "Prism_01", new Vector3(-2.2f, -0.18f, 0f));
                    SpawnMirror(p, rootGo.transform, "Mirror_01", new Vector3(2.2f, 2.2f, 0f), true, 45f);
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(0.8f, 0.35f, 0f)));  // Ember 0 ray
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(1.5f, -0.9f, 0f)));  // Leaf -20 ray
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(0.5f, -1.8f, 0f)));  // Sky -40 ray
                    break;

                case 7:
                    // L07: Colour Glass (Rooftops) - 2 lamps, 2 filters + ColourGlass
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -2); // left top y = -1.0
                    PaintRect(tilemap, tileAsset, 4, -5, 7, -2);   // right top y = -1.0
                    spawnTransform.position = new Vector3(-6.2f, -1.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(5.8f, -1.0f, 0f));
                    // Upper optical track through Ember Filter & Ember Glass onto fixed mirrors; Mirror_Lower at -35
                    // returns a 20 deg ramp over the gap. Lamp kept close to the 1.8x mirrors: works from -5 to +2 deg.
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(-0.8f, 2.2f, 0f), true, -55f);
                    SpawnFilter(p, rootGo.transform, "Filter_Ember", new Vector3(0.3f, 2.2f, 0f), BeamColor.Ember);
                    SpawnGlass(p, rootGo.transform, "Glass_Ember", new Vector3(1.2f, 2.2f, 0f), BeamColor.Ember);
                    SpawnMirror(p, rootGo.transform, "Mirror_Upper", new Vector3(5.0f, 2.2f, 0f), false, 45f);
                    SpawnMirror(p, rootGo.transform, "Mirror_Lower", new Vector3(4.9f, 0.5f, 0f), false, -35f);
                    rootGo.transform.Find("Mirror_Upper").localScale = new Vector3(1.8f, 1.8f, 1f);
                    rootGo.transform.Find("Mirror_Lower").localScale = new Vector3(1.8f, 1.8f, 1f);
                    // Second lamp + Sky filter for bonus stars (above main walkway)
                    SpawnLamp(p, rootGo.transform, "Lamp_02", new Vector3(-4.8f, 0.2f, 0f), true, 40f);
                    SpawnFilter(p, rootGo.transform, "Filter_Sky", new Vector3(-2.5f, 0.2f, 0f), BeamColor.Sky);
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(-1.5f, -1.15f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(1.0f, -0.25f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(2.8f, 0.4f, 0f)));
                    break;

                case 8:
                    // L08: Crystal Door (Dream sky) - 2 lamps, 1 prism, 1 mirror, CrystalSensor + DreamDoor
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -2); // left top y = -1.0
                    PaintRect(tilemap, tileAsset, 3, -5, 7, -2);   // right top y = -1.0
                    spawnTransform.position = new Vector3(-6.2f, -1.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(6.0f, -1.0f, 0f));
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(-3.8f, -1.02f, 0f), true, -55f);
                    SpawnLamp(p, rootGo.transform, "Lamp_02", new Vector3(-5.8f, 2.2f, 0f), true, -55f);
                    SpawnPrism(p, rootGo.transform, "Prism_01", new Vector3(-2.2f, 2.2f, 0f));
                    SpawnMirror(p, rootGo.transform, "Mirror_01", new Vector3(1.5f, 3.6f, 0f), true, -15f);
                    DreamDoor door8 = SpawnDoor(p, rootGo.transform, "DreamDoor_01", new Vector3(4.0f, 0.0f, 0f));
                    SpawnSensor(p, rootGo.transform, "CrystalSensor_01", new Vector3(4.0f, 2.2f, 0f), BeamColor.Leaf, new[] { door8 });
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(-1.0f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(1.5f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(4.8f, -0.45f, 0f)));
                    break;

                case 9:
                    // L09: Drifting Cloud (Dream sky) - 2 lamps, 2 mirrors, drifting cloud
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -2); // left top y = -1.0
                    PaintRect(tilemap, tileAsset, -1, -5, 1, -2);  // mid top y = -1.0
                    PaintRect(tilemap, tileAsset, 4, -5, 7, -2);   // right top y = -1.0
                    spawnTransform.position = new Vector3(-6.2f, -1.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(5.8f, -1.0f, 0f));
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(-3.8f, -1.02f, 0f), true, -55f);
                    SpawnLamp(p, rootGo.transform, "Lamp_02", new Vector3(1.4f, -1.02f, 0f), true, -55f);
                    SpawnMirror(p, rootGo.transform, "Mirror_01", new Vector3(-1.2f, 2.4f, 0f), true, 45f);
                    SpawnMirror(p, rootGo.transform, "Mirror_02", new Vector3(4.2f, 2.4f, 0f), true, -45f);
                    SpawnCloud(p, rootGo.transform, "DriftingCloud_01", new Vector3(2.8f, -0.2f, 0f),
                        new[] { new Vector2(0f, -2.6f), new Vector2(0f, 2.0f) }, 1.2f);
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(-2.0f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(2.8f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(3.6f, -0.45f, 0f)));
                    break;

                case 10:
                    // L10: The Long Night (Dream sky - Two-screen scroll)
                    PaintRect(tilemap, tileAsset, -8, -5, -4, -2); // start x in [-8,-3], top y = -1.0
                    PaintRect(tilemap, tileAsset, 3, -5, 7, -2);   // mid 1 x in [3,8], top y = -1.0
                    PaintRect(tilemap, tileAsset, 11, -5, 14, -2); // mid 2 x in [11,15], top y = -1.0
                    PaintRect(tilemap, tileAsset, 19, -5, 24, -2); // finale x in [19,25], top y = -1.0
                    spawnTransform.position = new Vector3(-6.2f, -1.0f, 0f);
                    goalBed = SpawnBed(p, rootGo.transform, new Vector3(22.5f, -1.0f, 0f));
                    // Screen 1: Prism splits -20 deg beam into horizontal Ember bridge
                    SpawnLamp(p, rootGo.transform, "Lamp_01", new Vector3(-4.2f, -0.52f, 0f), true, -55f);
                    SpawnPrism(p, rootGo.transform, "Prism_01", new Vector3(-2.7f, -0.96f, 0f));
                    // Screen 2a: Upper Filter + ColourGlass + Mirror bounce down to horizontal Ember bridge across Gap 2
                    SpawnLamp(p, rootGo.transform, "Lamp_02", new Vector3(6.6f, 2.2f, 0f), true, -55f);
                    SpawnFilter(p, rootGo.transform, "Filter_Ember", new Vector3(8.0f, 2.2f, 0f), BeamColor.Ember);
                    SpawnGlass(p, rootGo.transform, "Glass_Ember", new Vector3(9.5f, 2.2f, 0f), BeamColor.Ember);
                    SpawnMirror(p, rootGo.transform, "Mirror_02", new Vector3(11.8f, 2.2f, 0f), true, 0f);
                    SpawnMirror(p, rootGo.transform, "Mirror_02_Low", new Vector3(11.8f, -1.02f, 0f), false, -45f);
                    // Screen 2b: Leaf Filter + DriftingCloud + CrystalSensor + DreamDoor
                    SpawnLamp(p, rootGo.transform, "Lamp_03", new Vector3(14.2f, -1.02f, 0f), true, -55f);
                    SpawnFilter(p, rootGo.transform, "Filter_Leaf", new Vector3(15.6f, -1.02f, 0f), BeamColor.Leaf);
                    SpawnCloud(p, rootGo.transform, "DriftingCloud_01", new Vector3(17.0f, 4.5f, 0f),
                        new[] { new Vector2(0f, 0f), new Vector2(0f, -6.0f) }, 1.15f);
                    DreamDoor door10 = SpawnDoor(p, rootGo.transform, "DreamDoor_01", new Vector3(21.0f, 0.0f, 0f));
                    SpawnSensor(p, rootGo.transform, "CrystalSensor_01", new Vector3(19.8f, -1.02f, 0f), BeamColor.Leaf, new[] { door10 });
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(0.0f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(9.5f, -0.45f, 0f)));
                    stars.Add(SpawnStar(p, rootGo.transform, new Vector3(17.2f, -0.45f, 0f)));
                    break;
            }

            // Instantiate Nell at spawnTransform
            tmCol.ProcessTilemapChanges();
            comp.GenerateGeometry();
            GameObject nellGo = (GameObject)PrefabUtility.InstantiatePrefab(p.Nell, rootGo.transform);
            nellGo.transform.position = spawnTransform.position;
            SleepwalkerMotor motor = nellGo.GetComponent<SleepwalkerMotor>();
            motor.SetStartPose(spawnTransform.position, 1);

            levelRoot.Configure(def, motor, spawnTransform, 1, goalBed, stars.ToArray());
            EditorSceneManager.SaveScene(scene, $"{SceneRoot}/Levels/{def.sceneName}.unity");
        }

        private static void PaintRect(Tilemap tm, TileBase tile, int xMin, int yMin, int xMax, int yMax)
        {
            for (int x = xMin; x <= xMax; x++)
            {
                for (int y = yMin; y <= yMax; y++)
                {
                    tm.SetTile(new Vector3Int(x, y, 0), tile);
                }
            }
            tm.RefreshAllTiles();
        }

        private static Bed SpawnBed(PrefabAssets p, Transform parent, Vector3 pos)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.Bed, parent);
            go.transform.position = pos + new Vector3(0f, 0.9f, 0f);
            return go.GetComponent<Bed>();
        }

        private static DreamStar SpawnStar(PrefabAssets p, Transform parent, Vector3 pos)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.DreamStar, parent);
            go.transform.position = pos;
            return go.GetComponent<DreamStar>();
        }

        private static void SpawnLamp(PrefabAssets p, Transform parent, string name, Vector3 pos, bool free, float startAngleDeg)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(free ? p.LampFree : p.LampFixed, parent);
            go.name = name;
            go.transform.position = pos;
            if (free)
            {
                RotatableOptic rot = go.GetComponent<RotatableOptic>();
                rot.Configure(go.transform.Find("Head"), go.transform.Find("RotateRing")?.GetComponent<SpriteRenderer>(), 0.9f, false, -180f, 180f, startAngleDeg);
            }
            else
            {
                Transform head = go.transform.Find("Head");
                if (head != null) head.localEulerAngles = new Vector3(0f, 0f, startAngleDeg);
            }
        }

        private static void SpawnMirror(PrefabAssets p, Transform parent, string name, Vector3 pos, bool rotatable, float startAngleDeg)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(rotatable ? p.MirrorRotatable : p.MirrorFixed, parent);
            go.name = name;
            go.transform.position = pos;
            if (rotatable)
            {
                RotatableOptic rot = go.GetComponent<RotatableOptic>();
                rot.Configure(go.transform, go.transform.Find("RotateRing")?.GetComponent<SpriteRenderer>(), 0.9f, false, -180f, 180f, startAngleDeg);
            }
            else
            {
                go.transform.localEulerAngles = new Vector3(0f, 0f, startAngleDeg);
            }
        }

        private static void SpawnPrism(PrefabAssets p, Transform parent, string name, Vector3 pos)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.Prism, parent);
            go.name = name;
            go.transform.position = pos;
        }

        private static void SpawnFilter(PrefabAssets p, Transform parent, string name, Vector3 pos, BeamColor col)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.ColourFilter, parent);
            go.name = name;
            go.transform.position = pos;
            ColourFilter cf = go.GetComponent<ColourFilter>();
            cf.Configure(col, go.GetComponent<SpriteRenderer>(), go.transform.Find("ShapeIcon").GetComponent<SpriteRenderer>(), LoadShapeSprite(col));
        }

        private static void SpawnGlass(PrefabAssets p, Transform parent, string name, Vector3 pos, BeamColor col)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.ColourGlass, parent);
            go.name = name;
            go.transform.position = pos;
            ColourGlass cg = go.GetComponent<ColourGlass>();
            cg.Configure(col, go.GetComponent<SpriteRenderer>(), go.transform.Find("ShapeIcon").GetComponent<SpriteRenderer>(), LoadShapeSprite(col));
        }

        private static DreamDoor SpawnDoor(PrefabAssets p, Transform parent, string name, Vector3 pos)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.DreamDoor, parent);
            go.name = name;
            go.transform.position = pos;
            return go.GetComponent<DreamDoor>();
        }

        private static void SpawnSensor(PrefabAssets p, Transform parent, string name, Vector3 pos, BeamColor col, DreamDoor[] doors)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.CrystalSensor, parent);
            go.name = name;
            go.transform.position = pos;
            CrystalSensor cs = go.GetComponent<CrystalSensor>();
            cs.Configure(col, doors, go.GetComponent<SpriteRenderer>(), go.transform.Find("ShapeIcon").GetComponent<SpriteRenderer>(), LoadShapeSprite(col), go.transform.Find("Glow").GetComponent<SpriteRenderer>());
        }

        private static void SpawnCloud(PrefabAssets p, Transform parent, string name, Vector3 pos, Vector2[] waypoints, float speed)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.DriftingCloud, parent);
            go.name = name;
            go.transform.position = pos;
            go.GetComponent<WaypointMover>().Configure(waypoints, speed, true);
        }

        private static Sprite LoadShapeSprite(BeamColor col)
        {
            switch (col)
            {
                case BeamColor.Ember: return LoadSprite($"{ArtRoot}/Props/spr_shape_triangle.png");
                case BeamColor.Leaf: return LoadSprite($"{ArtRoot}/Props/spr_shape_circle.png");
                default: return LoadSprite($"{ArtRoot}/Props/spr_shape_square.png");
            }
        }

        // =========================================================================
        // UI & BUILD SETTINGS HELPERS
        // =========================================================================
        private static Canvas CreateCanvas(string name, int sortingOrder)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortingOrder;

            CanvasScaler cs = go.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            cs.matchWidthOrHeight = 1f;
            return c;
        }

        private static RectTransform CreateSafeRoot(Transform parent)
        {
            GameObject go = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image CreateFullScreenOverlay(string name, Transform parent, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            img.enabled = col.a > 0.005f;
            return img;
        }

        private static GameObject CreatePanel(string name, Transform parent, Sprite panelSpr, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = panelSpr;
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;
            return go;
        }

        private static Image CreateUiImage(string name, Transform parent, Sprite spr, Vector2 size, Vector2 pos)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.sprite = spr;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text CreateTmpText(string name, Transform parent, TMP_FontAsset font, float fontSize, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            TextMeshProUGUI txt = go.GetComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }

        private static Button CreateRoundIconButton(string name, Transform parent, Sprite bgSpr, Sprite iconSpr, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonFeedback));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            Image bg = go.GetComponent<Image>();
            bg.sprite = bgSpr;

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(rt, false);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.sizeDelta = size * 0.58f;
            Image icon = iconGo.GetComponent<Image>();
            icon.sprite = iconSpr;
            icon.raycastTarget = false;

            return go.GetComponent<Button>();
        }

        private static Button CreatePillButton(string name, Transform parent, Sprite bgSpr, TMP_FontAsset font, string label, Vector2 pos, Color textColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonFeedback));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(360f, 120f);
            rt.anchoredPosition = pos;
            Image bg = go.GetComponent<Image>();
            bg.sprite = bgSpr;
            bg.type = Image.Type.Sliced;

            TMP_Text txt = CreateTmpText("Label", rt, font, 42, textColor, TextAlignmentOptions.Center);
            txt.text = label;
            return go.GetComponent<Button>();
        }

        private static Toggle CreateSettingsToggle(string label, Transform parent, TMP_FontAsset font, Sprite panelSpr, UITheme theme, Vector2 pos)
        {
            GameObject go = new GameObject($"Toggle_{label}", typeof(RectTransform), typeof(Toggle), typeof(UIButtonFeedback));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(640f, 68f);
            rt.anchoredPosition = pos;

            TMP_Text txt = CreateTmpText("Label", rt, font, 36, theme.moonlight, TextAlignmentOptions.Left);
            txt.text = label;

            GameObject bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rt, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(1f, 0.5f);
            bgRt.anchorMax = new Vector2(1f, 0.5f);
            bgRt.pivot = new Vector2(1f, 0.5f);
            bgRt.sizeDelta = new Vector2(110f, 54f);
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = panelSpr;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = theme.dreamViolet;

            GameObject checkGo = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            checkGo.transform.SetParent(bgRt, false);
            RectTransform chRt = checkGo.GetComponent<RectTransform>();
            chRt.sizeDelta = new Vector2(88f, 40f);
            Image chImg = checkGo.GetComponent<Image>();
            chImg.sprite = panelSpr;
            chImg.type = Image.Type.Sliced;
            chImg.color = theme.lampGold;
            chImg.raycastTarget = false;

            Toggle t = go.GetComponent<Toggle>();
            t.targetGraphic = bgImg;
            t.graphic = chImg;
            return t;
        }

        private static AudioClip LoadAudio(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        private static void RegisterScenesInBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene($"{SceneRoot}/Core.unity", true),
                new EditorBuildSettingsScene($"{SceneRoot}/Title.unity", true),
                new EditorBuildSettingsScene($"{SceneRoot}/LevelMap.unity", true)
            };
            for (int i = 1; i <= 10; i++)
            {
                scenes.Add(new EditorBuildSettingsScene($"{SceneRoot}/Levels/L{i:00}.unity", true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
