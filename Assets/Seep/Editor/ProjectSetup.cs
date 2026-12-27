using System.IO;
using System.Linq;
using Seep.Core.Config;
using Seep.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Seep.Editor
{
    /// <summary>Creates generated project assets and builds. Run from the menu or with -executeMethod.</summary>
    public static class ProjectSetup
    {
        private const string ScenePath = "Assets/Seep/Main.unity";
        private const string ResourceFolder = "Assets/Seep/UI/Resources/";
        private const string PanelPath = ResourceFolder + "Panel.asset";
        private const string IconFolder = "Assets/Seep/Icons/";
        private const string PipelineFolder = "Assets/Seep/Rendering";

        [MenuItem("Seep/Set up project")]
        public static void Run()
        {
            CopyTexts();
            CreatePanel();
            CreatePipeline();
            CreateScene();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Seep/Build Android APK (test)")]
        public static void BuildApk() => Build(false);

        [MenuItem("Seep/Build Android App Bundle")]
        public static void BuildBundle() => Build(true);

        /// <summary>The store bundle with the debug key, to check its content. Google Play refuses this file.</summary>
        [MenuItem("Seep/Build Android App Bundle (check only)")]
        public static void BuildCheckBundle() => Build(true, true);

        /// <summary>
        /// The signed store bundle on a build server (.github/workflows/android-release.yml). The key comes from the command line,
        /// because the build container does not get the workflow's environment; version and server come from the .env the workflow writes.
        /// </summary>
        public static void BuildCi()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string Arg(string name)
            {
                int at = System.Array.IndexOf(args, "-" + name);
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : string.Empty;
            }
            Build(true, false, name => Arg(name switch
            {
                "SEEP_KEYSTORE" => "androidKeystoreName",
                "SEEP_KEYSTORE_PASSWORD" => "androidKeystorePass",
                "SEEP_KEY_ALIAS" => "androidKeyaliasName",
                _ => "androidKeyaliasPass",
            }));
        }

        /// <summary>The app shows the same privacy policy and terms as the server, and knows the server from the build settings.</summary>
        private static void CopyTexts()
        {
            Directory.CreateDirectory(ResourceFolder);
            File.Copy("docs/privacy-policy.md", ResourceFolder + "Privacy.txt", true);
            File.Copy("docs/terms.md", ResourceFolder + "Terms.txt", true);
            File.WriteAllText(ResourceFolder + "Server.txt", AppConfig.Load(".env").ServerUrl);
            AssetDatabase.Refresh();
        }

        /// <summary>Poppins has no Gurmukhi letters and no suit symbols, so two more fonts fill the gaps.</summary>
        private static PanelTextSettings CreateTextSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(ResourceFolder + "Text.asset");
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelTextSettings>();
                AssetDatabase.CreateAsset(settings, ResourceFolder + "Text.asset");
            }
            settings.fallbackFontAssets = new[] { "NotoSansGurmukhi", "CardSuits" }.Select(name =>
            {
                var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(ResourceFolder + "Fonts/" + name + ".asset");
                if (existing != null) return existing;
                FontAsset font = FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(ResourceFolder + "Fonts/" + name + ".ttf"));
                font.name = name;
                AssetDatabase.CreateAsset(font, ResourceFolder + "Fonts/" + name + ".asset");
                font.material.name = name + " material";
                AssetDatabase.AddObjectToAsset(font.material, font);
                foreach (Texture2D atlas in font.atlasTextures)
                {
                    atlas.name = name + " atlas";
                    AssetDatabase.AddObjectToAsset(atlas, font);
                }
                return font;
            }).ToList();
            EditorUtility.SetDirty(settings);
            return settings;
        }

        private static void CreatePanel()
        {
            PanelTextSettings text = CreateTextSettings();
            if (AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath) != null) return;
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.textSettings = text;
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Seep/UI/Resources/App.tss");
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            AssetDatabase.CreateAsset(panel, PanelPath);
        }

        private static void CreatePipeline()
        {
            string assetPath = PipelineFolder + "/Pipeline.asset";
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath) != null) return;
            Directory.CreateDirectory(PipelineFolder);
            var renderer = ScriptableObject.CreateInstance<Renderer2DData>();
            AssetDatabase.CreateAsset(renderer, PipelineFolder + "/Renderer2D.asset");
            UniversalRenderPipelineAsset pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, assetPath);
            GraphicsSettings.defaultRenderPipeline = pipeline;
        }

        private static void CreateScene()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camera = new GameObject("Camera").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(0x0A, 0x1B, 0x30, 255);
                camera.cullingMask = 0;
                camera.orthographic = true;
                camera.gameObject.AddComponent<AudioListener>();
                new GameObject("App").AddComponent<App>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void ConfigurePlayer()
        {
            AppConfig config = AppConfig.Load(".env");
            PlayerSettings.companyName = "Devinder Singh Panesar";
            PlayerSettings.productName = "Seep";
            PlayerSettings.bundleVersion = config.VersionName;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, config.PackageId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)config.MinSdk;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.Android.bundleVersionCode = config.VersionCode;
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2, SplashLogo()) };
            PlayerSettings.SplashScreen.backgroundColor = new Color32(0x0A, 0x1B, 0x30, 255);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { Icon("Icon") }, IconKind.Any);
#if UNITY_ANDROID
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive);
            foreach (PlatformIcon icon in icons) icon.SetTextures(Icon("IconBackground"), Icon("IconForeground"), Icon("IconMonochrome"));
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive, icons);
#endif
        }

        private static Sprite SplashLogo()
        {
            const string path = IconFolder + "Splash.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Texture2D Icon(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(IconFolder + name + ".png");

        /// <param name="readKey">Where the upload key's four values come from; the environment when null.</param>
        private static void Build(bool bundle, bool checkOnly = false, System.Func<string, string> readKey = null)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("Switch the platform to Android first (or start Unity with -buildTarget Android).");
            ConfigurePlayer();
            CopyTexts();
            string server = AppConfig.Load(".env").ServerUrl;
            if (bundle && !checkOnly && server.StartsWith("http:", System.StringComparison.Ordinal)) throw new BuildFailedException("A release needs an https game server (SEEP_SERVER_URL).");
            EditorUserBuildSettings.buildAppBundle = bundle;
            Directory.CreateDirectory("Builds");
            try
            {
                if (bundle && !checkOnly) UseReleaseKey(readKey ?? System.Environment.GetEnvironmentVariable);
                BuildPlayer("Builds/seep" + (checkOnly ? "-check" : string.Empty) + (bundle ? ".aab" : ".apk"));
            }
            finally
            {
                PlayerSettings.Android.useCustomKeystore = false;
                PlayerSettings.Android.keystoreName = PlayerSettings.Android.keyaliasName = string.Empty;
                PlayerSettings.Android.keystorePass = PlayerSettings.Android.keyaliasPass = string.Empty;
            }
        }

        /// <summary>Release bundles must be signed with the upload key, whose details stay out of the project.</summary>
        private static void UseReleaseKey(System.Func<string, string> read)
        {
            string Need(string name)
            {
                string value = read(name);
                return string.IsNullOrEmpty(value) ? throw new BuildFailedException("Set " + name + " to sign the release bundle (see .env.example).") : value;
            }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Need("SEEP_KEYSTORE");
            PlayerSettings.Android.keystorePass = Need("SEEP_KEYSTORE_PASSWORD");
            PlayerSettings.Android.keyaliasName = Need("SEEP_KEY_ALIAS");
            PlayerSettings.Android.keyaliasPass = Need("SEEP_KEY_PASSWORD");
        }

        private static void BuildPlayer(string path)
        {
            // With a broken Library folder Unity packs the scene without its scripts, only warns, and calls it a success: a blank app.
            bool lost = false;
            void Watch(string message, string stack, LogType type) => lost |= message.Contains("missing or no valid script");
            BuildReport report;
            Application.logMessageReceived += Watch;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
                    locationPathName = path,
                    target = BuildTarget.Android,
                });
            }
            finally
            {
                Application.logMessageReceived -= Watch;
            }
            if (lost) throw new BuildFailedException("The app would stay blank: the scene has lost its scripts. Delete the Library folder and build again.");
            if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("Android build failed: " + report.summary.result);
        }
    }
}
