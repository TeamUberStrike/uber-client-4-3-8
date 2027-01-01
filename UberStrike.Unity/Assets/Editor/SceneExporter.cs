using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Cmune.DataCenter.Common.Entities;
using UnityEditor;
using UnityEngine;

public class SceneExporter
{
    public const string BaseContentUrlProduction = "https://client.uberstrike.com/";
    public const string BaseContentUrlExternalQA = "https://client-qa.uberstrike.com/";
    public const string BaseContentUrlInternalDev = "https://client-dev.uberstrike.com/";

    public const string BaseWebServiceUrlProduction = "https://ws.uberstrike.com/";
    public const string BaseWebServiceUrlExternalQA = "https://ws-qa.uberstrike.com/";
    public const string BaseWebServiceUrlInternalDev = "https://ws-dev.uberstrike.com/";
    public const string BaseWebServiceUrlLocalhost = "http://localhost:9000/";

    public static readonly string WebPlayerFolder = Application.dataPath + "/../Latest/WebPlayer";
    public static readonly string WindowsStandaloneFolder = Application.dataPath + "/../Latest/WindowsStandalone";
    public static readonly string Windows64StandaloneFolder = Application.dataPath + "/../Latest/Windows64Standalone";
    public static readonly string OsxStandaloneFolder = Application.dataPath + "/../Latest/OsxStandalone";
    public static readonly string MacAppStoreStandaloneFolder = Application.dataPath + "/../Latest/MacAppStoreStandalone";
    public static readonly string AndroidFolder = Application.dataPath + "/../Latest/Android";
    public static readonly string IOSBuildFolder = Application.dataPath + "/../BuildIos/";

    public const string SceneFolder = "Assets/Scenes/";
    public const string SplashScene = "Splash";
    public const string SplashSceneWeb = "SplashWeb";
    public const string SplashSceneMobile = "SplashMobile";
    public const string MainScene = "Latest";
    public const string SpaceshipScene = "LevelSpaceship";
    //TODO: read out version from ClientSdk 
    public const string ApiVersion = "4.3.7";

    // Make sure these entries match the current maps in instrumentation
    internal static IDictionary<int, string> MapsToExport = new Dictionary<int, string>()
    { 
        { 1, "LevelMonkeyIsland" },
        { 2, "LevelLostParadise2" },
        { 3, "LevelTheWarehouse" },
        { 4, "LevelTempleOfTheRaven" },
        { 5, "LevelFortWinter" },
        { 6, "LevelGideonsTower" },
        { 7, "LevelSkyGarden" },
        { 8, "LevelCuberStrike" },
        { 10, "LevelSpaceportAlpha" },
     };

    #region Android

    [MenuItem("File/Build UberStrike/Internal Dev/Android")]
    public static void BuildAndroidDev()
    {
        BuildAndroid(WebserviceLocation.InternalDev);
    }

    [MenuItem("File/Build UberStrike/Internal Dev/Android (Main Only)")]
    public static void BuildAndroidDevMainOnly()
    {
        BuildAndroid(WebserviceLocation.InternalDev, BuildType.Dev, false, false);
    }

    [MenuItem("File/Build UberStrike/Local/Android")]
    public static void BuildAndroidLocal()
    {
        BuildAndroid(WebserviceLocation.Localhost);
    }

    [MenuItem("File/Build UberStrike/Local/Android (Main Only)")]
    public static void BuildAndroidLocalMainOnly()
    {
        BuildAndroid(WebserviceLocation.Localhost, BuildType.Dev, false, false);
    }

    [MenuItem("File/Build UberStrike/External QA/Android")]
    public static void BuildAndroidQa()
    {
        BuildAndroid(WebserviceLocation.ExternalQA, BuildType.Staging);
    }

    [MenuItem("File/Build UberStrike/External QA/Android (Main Only)")]
    public static void BuildAndroidQaMainOnly()
    {
        BuildAndroid(WebserviceLocation.ExternalQA, BuildType.Staging, false, false);
    }

    [MenuItem("File/Build UberStrike/Production/Android")]
    public static void BuildAndroidProd()
    {
        BuildAndroid(WebserviceLocation.Production, BuildType.Prod);
    }

    [MenuItem("File/Build UberStrike/Production/Android (Main Only)")]
    public static void BuildAndroidProdMainOnly()
    {
        BuildAndroid(WebserviceLocation.Production, BuildType.Prod, false, false);
    }

    public static void BuildAndroid(WebserviceLocation wsLocation, BuildType buildType = BuildType.Dev, bool buildAllMaps = true, bool buildSplashLoader = true)
    {
        ApplicationDataManager.BuildVersion = ApplicationDataManager.ResolveBuildVersion();
        if (!string.IsNullOrEmpty(ApplicationDataManager.BuildVersion))
            PlayerSettings.bundleVersion = ApplicationDataManager.BuildVersion;
        PlayerSettings.Android.bundleVersionCode = int.Parse(ResolveShortVersion().Replace(".", ""));

        WriteConfigurationXml(Application.dataPath + "/Resources/UberStrike.xml", buildType, wsLocation, ChannelType.Android);
        AssetDatabase.ImportAsset("Assets/Resources/UberStrike.xml");

        PrepareBuildFolder(AndroidFolder);
        BuildAndroidPlayer(AndroidFolder, buildAllMaps, buildSplashLoader, BuildOptions.None);
    }

    private static void BuildAndroidPlayer(string buildFolder, bool buildAllMaps, bool buildSplashLoader, BuildOptions buildOptions = BuildOptions.BuildAdditionalStreamedScenes)
    {
        string path = string.Empty;

        List<string> scenesToBuild = new List<string>();

        if (buildSplashLoader)
        {
            scenesToBuild.Add(SceneFolder + SplashSceneMobile + ".unity");
        }

        scenesToBuild.Add(SceneFolder + MainScene + ".unity");
        scenesToBuild.Add(SceneFolder + SpaceshipScene + ".unity");

        if (buildAllMaps)
        {
            scenesToBuild.Add(SceneFolder + MapsToExport[1] + ".unity");
            scenesToBuild.Add(SceneFolder + MapsToExport[2] + ".unity");
            scenesToBuild.Add(SceneFolder + MapsToExport[3] + ".unity");
            scenesToBuild.Add(SceneFolder + MapsToExport[4] + ".unity");
            scenesToBuild.Add(SceneFolder + MapsToExport[5] + ".unity");
            scenesToBuild.Add(SceneFolder + MapsToExport[6] + ".unity");
            scenesToBuild.Add(SceneFolder + MapsToExport[7] + ".unity");
            scenesToBuild.Add(SceneFolder + MapsToExport[8] + ".unity");
            scenesToBuild.Add(SceneFolder + MapsToExport[10] + ".unity");
        }

        // Setup the correct output path
        path = ApplicationDataManager.StandaloneFilename + ".apk";

        var buildResult = BuildPipeline.BuildPlayer(scenesToBuild.ToArray(), string.Format("{0}/{1}", buildFolder, path), BuildTarget.Android, buildOptions);
        if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.LogError("BuildPlayer failed: " + buildResult.summary.result);
            return;
        }
    }

    #endregion

    #region iOS

    [MenuItem("File/Build UberStrike/Internal Dev/iOS")]
    public static void BuildiOS()
    {
        BuildiOS(WebserviceLocation.InternalDev);
    }

    [MenuItem("File/Build UberStrike/Internal Dev/iOS (Main Only)")]
    public static void BuildiOSMainOnly()
    {
        BuildiOS(WebserviceLocation.InternalDev, BuildType.Dev, false);
    }

    [MenuItem("File/Build UberStrike/Local/iOS")]
    public static void BuildiOSLocal()
    {
        BuildiOS(WebserviceLocation.Localhost);
    }

    [MenuItem("File/Build UberStrike/Local/iOS (Main Only)")]
    public static void BuildiOSLocalMainOnly()
    {
        BuildiOS(WebserviceLocation.Localhost, BuildType.Dev, false);
    }

    [MenuItem("File/Build UberStrike/External QA/iOS")]
    public static void BuildiOSQa()
    {
        BuildiOS(WebserviceLocation.ExternalQA, BuildType.Staging);
    }

    [MenuItem("File/Build UberStrike/External QA/iOS (Main Only)")]
    public static void BuildiOSQaMainOnly()
    {
        BuildiOS(WebserviceLocation.ExternalQA, BuildType.Staging, false);
    }

    [MenuItem("File/Build UberStrike/Production/iOS")]
    public static void BuildiOSProd()
    {
        BuildiOS(WebserviceLocation.Production, BuildType.Prod);
    }

    [MenuItem("File/Build UberStrike/Production/iOS (Main Only)")]
    public static void BuildiOSProdMainOnly()
    {
        BuildiOS(WebserviceLocation.Production, BuildType.Prod, false);
    }

    public static void BuildiOS(WebserviceLocation wsLocation, BuildType buildType = BuildType.Dev, bool buildAllMaps = true, bool buildSplashLoader = false, BuildOptions buildOptions = BuildOptions.None)
    {
        ApplicationDataManager.BuildVersion = ApplicationDataManager.ResolveBuildVersion();
        PlayerSettings.bundleVersion = ResolveShortVersion();
        PlayerSettings.iOS.buildNumber = ResolveShortVersion();

        WriteConfigurationXml(Application.dataPath + "/Resources/UberStrike.xml", buildType, wsLocation, ChannelType.IPad);
        AssetDatabase.ImportAsset("Assets/Resources/UberStrike.xml");

        string[] scenesToBuild;

        if (buildAllMaps)
        {
            // Build exactly the scene list from Editor Build Settings (SplashMobile, Latest and
            // every Level* scene), matching a Build Settings UI export. The old hardcoded list
            // omitted SplashMobile and several maps, which broke device builds.
            scenesToBuild = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        }
        else
        {
            List<string> scenes = new List<string>();

            if (buildSplashLoader)
            {
                scenes.Add(SceneFolder + SplashSceneMobile + ".unity");
            }

            scenes.Add(SceneFolder + MainScene + ".unity");
            scenes.Add(SceneFolder + SpaceshipScene + ".unity");
            scenesToBuild = scenes.ToArray();
        }

        //PrepareiOSBuildFolder(IOSBuildFolder);
        var buildResult = BuildPipeline.BuildPlayer(scenesToBuild, IOSBuildFolder, BuildTarget.iOS, buildOptions);
        if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.LogError("BuildPlayer failed: " + buildResult.summary.result);
            return;
        }
    }

    #endregion

    #region Mac App Store

    [MenuItem("File/Build UberStrike/Internal Dev/Mac App Store")]
    public static void BuildMacAppStoreStandaloneDev()
    {
        BuildMacAppStoreStandalone(true, true);
        WriteConfigurationXml(MacAppStoreStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.MacAppStore);
    }

    [MenuItem("File/Build UberStrike/Local/Mac App Store")]
    public static void BuildMacAppStoreStandaloneLocal()
    {
        BuildMacAppStoreStandalone(true, true);
        WriteConfigurationXml(MacAppStoreStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.MacAppStore);
    }

    [MenuItem("File/Build UberStrike/Local/Mac App Store (Main Only)")]
    public static void BuildMacAppStoreStandaloneLocalMainOnly()
    {
        BuildMacAppStoreStandalone(false, true);
        WriteConfigurationXml(MacAppStoreStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.MacAppStore);
    }

    [MenuItem("File/Build UberStrike/Internal Dev/Mac App Store (Main Only)")]
    public static void BuildMacAppStoreStandaloneDevMainOnly()
    {
        BuildMacAppStoreStandalone(false, true);
        WriteConfigurationXml(MacAppStoreStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.MacAppStore);
    }

    [MenuItem("File/Build UberStrike/External QA/Mac App Store")]
    public static void BuildMacAppStoreStandaloneExternalQA()
    {
        BuildMacAppStoreStandalone(true, true);
        WriteConfigurationXml(MacAppStoreStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.MacAppStore);
    }

    [MenuItem("File/Build UberStrike/External QA/Mac App Store (Main Only)")]
    public static void BuildMacAppStoreStandaloneExternalQAMainOnly()
    {
        BuildMacAppStoreStandalone(false, false);
        WriteConfigurationXml(MacAppStoreStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.MacAppStore);
    }

    [MenuItem("File/Build UberStrike/Production/Mac App Store")]
    public static void BuildMacAppStoreStandaloneProd()
    {
        BuildMacAppStoreStandalone(true, false);
        WriteConfigurationXml(MacAppStoreStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.MacAppStore);
    }

    [MenuItem("File/Build UberStrike/Production/Mac App Store (Main Only)")]
    public static void BuildMacAppStoreStandaloneProdMainOnly()
    {
        BuildMacAppStoreStandalone(false, false);
        WriteConfigurationXml(MacAppStoreStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.MacAppStore);
    }

    public static void BuildMacAppStoreStandalone(bool buildAllMaps = true, bool useLogging = false)
    {
        PlayerSettings.useMacAppStoreValidation = true;
        PlayerSettings.usePlayerLog = useLogging;

        PrepareBuildFolder(MacAppStoreStandaloneFolder);
        BuildSplashPlayer(MacAppStoreStandaloneFolder, BuildTarget.StandaloneOSXIntel);
        BuildMainScene(MacAppStoreStandaloneFolder, BuildTarget.StandaloneOSXIntel);
        if (buildAllMaps) BuildMapScenes(MacAppStoreStandaloneFolder, BuildTarget.StandaloneOSXIntel);
    }

    #endregion

    #region OSX Standalone

    [MenuItem("File/Build UberStrike/Internal Dev/OSX Standalone Intel")]
    public static void BuildOsxStandaloneDev()
    {
        BuildOsxStandalone();

        WriteConfigurationXml(OsxStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.OSXStandalone);
    }

    [MenuItem("File/Build UberStrike/Local/OSX Standalone")]
    public static void BuildOsxStandaloneLocal()
    {
        BuildOsxStandalone();

        WriteConfigurationXml(OsxStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.OSXStandalone);
    }

    [MenuItem("File/Build UberStrike/Local/OSX Standalone (Main Only)")]
    public static void BuildOsxStandaloneLocalMain()
    {
        BuildOsxStandalone(false);

        WriteConfigurationXml(OsxStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.OSXStandalone);
    }

    [MenuItem("File/Build UberStrike/Internal Dev/OSX Standalone Intel (Main Only)")]
    public static void BuildOsxStandaloneDevMain()
    {
        BuildOsxStandalone(false);

        WriteConfigurationXml(OsxStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.OSXStandalone);
    }

    [MenuItem("File/Build UberStrike/External QA/OSX Standalone")]
    public static void BuildOsxStandaloneQa()
    {
        BuildOsxStandalone();

        WriteConfigurationXml(OsxStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.OSXStandalone);
    }

    [MenuItem("File/Build UberStrike/External QA/OSX Standalone (Main Only)")]
    public static void BuildOsxStandaloneQaMain()
    {
        BuildOsxStandalone(false);

        WriteConfigurationXml(OsxStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.OSXStandalone);
    }

    public static void BuildOsxStandalone(bool buildAllMaps = true)
    {
        PlayerSettings.useMacAppStoreValidation = false;
        PlayerSettings.usePlayerLog = true;

        PrepareBuildFolder(OsxStandaloneFolder);
        BuildSplashPlayer(OsxStandaloneFolder, BuildTarget.StandaloneOSXIntel);
        BuildMainScene(OsxStandaloneFolder, BuildTarget.StandaloneOSXIntel);
        if (buildAllMaps) BuildMapScenes(OsxStandaloneFolder, BuildTarget.StandaloneOSXIntel);
    }

    [MenuItem("File/Build UberStrike/Production/OSX Standalone")]
    public static void BuildOsxStandaloneProd()
    {
        // Prepare custom build options here
        PlayerSettings.useMacAppStoreValidation = false;
        PlayerSettings.usePlayerLog = true;

        PrepareBuildFolder(OsxStandaloneFolder);
        BuildSplashPlayer(OsxStandaloneFolder, BuildTarget.StandaloneOSXIntel);
        BuildMainScene(OsxStandaloneFolder, BuildTarget.StandaloneOSXIntel);
        BuildMapScenes(OsxStandaloneFolder, BuildTarget.StandaloneOSXIntel);
        WriteConfigurationXml(OsxStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.OSXStandalone);
    }

    [MenuItem("File/Build UberStrike/Production/OSX Standalone (Main Only)")]
    public static void BuildOsxStandaloneProdMainOnly()
    {
        // Prepare custom build options here
        PlayerSettings.useMacAppStoreValidation = false;
        PlayerSettings.usePlayerLog = true;

        PrepareBuildFolder(OsxStandaloneFolder);
        BuildSplashPlayer(OsxStandaloneFolder, BuildTarget.StandaloneOSXIntel);
        BuildMainScene(OsxStandaloneFolder, BuildTarget.StandaloneOSXIntel);

        WriteConfigurationXml(OsxStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.OSXStandalone);
    }

    #endregion

    #region Windows 64bit Standalone (Easy Anti-Cheat)

    // Easy Anti-Cheat only runs in the 64bit player. Package the result with package-eac.py.
    [MenuItem("File/Build UberStrike/Local/Windows Standalone 64bit (EAC)")]
    public static void BuildWindows64StandaloneLocal()
    {
        BuildWindows64Standalone(BuildType.Dev, WebserviceLocation.Localhost);
    }

    [MenuItem("File/Build UberStrike/Internal Dev/Windows Standalone 64bit (EAC)")]
    public static void BuildWindows64StandaloneDev()
    {
        BuildWindows64Standalone(BuildType.Dev, WebserviceLocation.InternalDev);
    }

    [MenuItem("File/Build UberStrike/External QA/Windows Standalone 64bit (EAC)")]
    public static void BuildWindows64StandaloneQa()
    {
        BuildWindows64Standalone(BuildType.Staging, WebserviceLocation.ExternalQA);
    }

    [MenuItem("File/Build UberStrike/Production/Windows Standalone 64bit (EAC)")]
    public static void BuildWindows64StandaloneProd()
    {
        string keys = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile) + "/eac-keys";
        if (!File.Exists(keys + "/base_private.key") || !File.Exists(keys + "/base_public.cer"))
            throw new UnityEditor.Build.BuildFailedException("base_private.key or base_public.cer is missing in " + keys + ": see Easy Anti-Cheat in README.md");

        BuildWindows64StandaloneProdUnsigned();
        BuildWindowsSetup(keys);
    }

    // only for GitHub: unity-builds.yml signs after the build and fails without the keys
    public static void BuildWindows64StandaloneProdUnsigned()
    {
        BuildWindows64Standalone(BuildType.Prod, WebserviceLocation.Production);
    }

    // The download for players, Latest/UberStrikeSetup.exe: signs the build with our keys and packs it with Inno Setup
    private static void BuildWindowsSetup(string keys)
    {
        bool windows = Application.platform == RuntimePlatform.WindowsEditor;
        string root = Path.GetFullPath(Application.dataPath + "/../..");
        string game = Path.GetFullPath(Application.dataPath + "/../Latest/UberStrike");
        if (Directory.Exists(game)) Directory.Delete(game, true);
        RunTool(windows ? "python" : "python3", string.Format("package-eac.py --keys \"{0}\" --out \"{1}\"", keys, game), root);
        if (windows)
        {
            string productId = JsonUtility.FromJson<EosConfig>(File.ReadAllText(Application.streamingAssetsPath + "/eos-config.json")).productId;
            RunTool(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ProgramFilesX86) + "/Inno Setup 6/ISCC.exe",
                string.Format("/DMyAppVersion={0} /DProductId={1} Installers/Windows/UberStrikeInstaller.iss", ResolveShortVersion(), productId), root);
        }
        Debug.Log("For players: " + game + (windows ? "Setup.exe" : ".zip (UberStrikeSetup.exe needs Windows)"));
    }

    [System.Serializable] private class EosConfig { public string productId; }

    private static void BuildWindows64Standalone(BuildType buildType, WebserviceLocation webserviceLocation)
    {
        // with the dev login everybody can play as anybody
        string nakama = Application.streamingAssetsPath + "/nakama.json";
        if (buildType == BuildType.Prod && UberStrike.Realtime.NakamaAdapter.NakamaConfig.Load(File.ReadAllText(nakama), null).DevAuth)
            throw new UnityEditor.Build.BuildFailedException(nakama + ": devAuth is true. Set the values of the production server, see Easy Anti-Cheat in README.md");

        DownloadEosSdk();
        BuildWindowsStandalone(true, Windows64StandaloneFolder, BuildTarget.StandaloneWindows64);
        BuildWatcher(Windows64StandaloneFolder + "/UberStrikeWatch.exe");

        WriteConfigurationXml(Windows64StandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", buildType, webserviceLocation, ChannelType.WindowsStandalone);
    }

    // Epic's SDK is not in this public repository (Epic's licence). The first build takes it from the public Unity plugin that
    // PlayEveryWare makes with Epic, the same version as in nakama/server/Dockerfile of photon-migration.
    // New version: change the address and empty the checksum, the build then stops and says the new one.
    private const string EosSdkUrl = "https://github.com/EOS-Contrib/eos_plugin_for_unity/releases/download/v6.1.2/com.playeveryware.eos-6.1.2.tgz";
    private const string EosSdkSha256 = "aaf4d46b8c35a852366bb46b19a4b1e50af92d2ab7eb6f2d9101b8881050affd"; // one for all files

    private static void DownloadEosSdk()
    {
        string folder = Application.dataPath + "/Plugins/EOS";
        if (Directory.Exists(folder) && Checksum(folder) == EosSdkSha256) return;

        string temp = Path.GetFullPath(FileUtil.GetUniqueTempPathInProject());
        Directory.CreateDirectory(temp);
        EditorUtility.DisplayProgressBar("Easy Anti-Cheat", "Downloading Epic's SDK (90 MB)", 0.5f);
        try
        {
            using (var web = new System.Net.WebClient())
                web.DownloadFile(EosSdkUrl, temp + "/sdk.tgz");
            const string dll = "package/Runtime/Windows/x64/EOSSDK-Win64-Shipping.dll";
            RunTool("tar", "-xzf sdk.tgz package/Runtime/EOS_SDK/Core package/Runtime/EOS_SDK/Generated " + dll + " " + dll + ".meta"
                + " package/bin~/EAC package/PlatformSpecificAssets~/EOS/Windows", temp);
            // signing tool and launcher for package-eac.py, Unity skips folders that end with ~
            Directory.Move(temp + "/package/bin~/EAC", temp + "/package/Runtime/EAC~");
            Directory.Move(temp + "/package/PlatformSpecificAssets~/EOS/Windows", temp + "/package/Runtime/EAC~/Launcher");
            File.WriteAllText(temp + "/package/Runtime/EpicOnlineServices.asmdef",
                "{\"name\": \"EpicOnlineServices\", \"includePlatforms\": [\"WindowsStandalone64\"], \"autoReferenced\": true}");
            string sum = Checksum(temp + "/package/Runtime");
            if (sum != EosSdkSha256)
                throw new UnityEditor.Build.BuildFailedException("Wrong checksum " + sum + ": " + EosSdkUrl);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.Move(temp + "/package/Runtime", folder);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            FileUtil.DeleteFileOrDirectory(temp);
        }
        AssetDatabase.Refresh();
    }

    // one SHA-256 over all files of the folder, without the .meta files: Unity makes some of them new on every PC
    private static string Checksum(string folder)
    {
        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta"))
            .OrderBy(f => f.Replace('\\', '/'), System.StringComparer.Ordinal);
        using (var sha = System.Security.Cryptography.SHA256.Create())
            return string.Concat(sha.ComputeHash(files.SelectMany(File.ReadAllBytes).ToArray()).Select(b => b.ToString("x2")));
    }

    private static void RunTool(string tool, string arguments, string folder)
    {
        var start = new System.Diagnostics.ProcessStartInfo(tool, arguments)
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder };
        using (var p = System.Diagnostics.Process.Start(start))
        {
            var errors = p.StandardError.ReadToEndAsync();
            string log = p.StandardOutput.ReadToEnd() + errors.Result;
            p.WaitForExit();
            if (p.ExitCode != 0)
                throw new UnityEditor.Build.BuildFailedException(tool + ": " + log);
        }
    }

    // tools/UberStrikeWatch, compiled with the C# compiler of this editor against .NET Framework 4.5 (part of Windows),
    // not against Mono: that has methods which Windows does not have
    private static void BuildWatcher(string output)
    {
        string mono = EditorApplication.applicationContentsPath + "/MonoBleedingEdge";
        RunTool(mono + "/bin/mono" + (Application.platform == RuntimePlatform.WindowsEditor ? ".exe" : ""),
            string.Format("\"{0}/lib/mono/4.5/csc.exe\" -nologo -noconfig -nostdlib \"-r:{0}/lib/mono/4.5-api/mscorlib.dll\" \"-r:{0}/lib/mono/4.5-api/System.dll\" -target:winexe -optimize+ \"-out:{1}\" \"{2}\"",
                mono, Path.GetFullPath(output), Path.GetFullPath(Application.dataPath + "/../../tools/UberStrikeWatch/UberStrikeWatch.cs")),
            Application.dataPath);
    }

    #endregion

    #region Windows Standalone

    [MenuItem("File/Build UberStrike/Internal Dev/Windows Standlone")]
    public static void BuildWindowsStandaloneDev()
    {
        BuildWindowsStandalone();

        WriteConfigurationXml(WindowsStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.WindowsStandalone);
    }

    [MenuItem("File/Build UberStrike/Local/Windows Standlone")]
    public static void BuildWindowsStandaloneLocal()
    {
        BuildWindowsStandalone();

        WriteConfigurationXml(WindowsStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.WindowsStandalone);
    }

    [MenuItem("File/Build UberStrike/Local/Windows Standalone (Main Only)")]
    public static void BuildWindowsStandaloneLocalMain()
    {
        BuildWindowsStandalone(false);

        WriteConfigurationXml(WindowsStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.WindowsStandalone);
    }

    [MenuItem("File/Build UberStrike/External QA/Windows Standalone (Main Only)")]
    public static void BuildWindowsStandaloneDevMain()
    {
        BuildWindowsStandalone(false);

        WriteConfigurationXml(WindowsStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.WindowsStandalone);
    }

    [MenuItem("File/Build UberStrike/External QA/Windows Standlone")]
    public static void BuildWindowsStandaloneQa()
    {
        BuildWindowsStandalone();

        WriteConfigurationXml(WindowsStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.WindowsStandalone);
    }

    [MenuItem("File/Build UberStrike/Internal Dev/Windows Standalone (Main Only)")]
    public static void BuildWindowsStandaloneQaMain()
    {
        BuildWindowsStandalone(false);

        WriteConfigurationXml(WindowsStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.WindowsStandalone);
    }

    [MenuItem("File/Build UberStrike/Production/Windows Standalone (Main Only)")]
    public static void BuildWindowsStandaloneProdMain()
    {
        BuildWindowsStandalone(false);

        WriteConfigurationXml(WindowsStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.WindowsStandalone);
    }

    [MenuItem("File/Build UberStrike/Production/Windows Standalone")]
    public static void BuildWindowsStandaloneProd()
    {
        BuildWindowsStandalone();

        WriteConfigurationXml(WindowsStandaloneFolder + "/" + ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.StandaloneFilename + ".xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.WindowsStandalone);
    }

    public static void BuildWindowsStandalone(bool buildMaps = true)
    {
        BuildWindowsStandalone(buildMaps, WindowsStandaloneFolder, BuildTarget.StandaloneWindows);
    }

    private static void BuildWindowsStandalone(bool buildMaps, string buildFolder, BuildTarget buildTarget)
    {
        PlayerSettings.useMacAppStoreValidation = false;
        PlayerSettings.usePlayerLog = true;

        PrepareBuildFolder(buildFolder);
        BuildSplashPlayer(buildFolder, buildTarget);
        BuildMainScene(buildFolder, buildTarget);
        if (buildMaps) BuildMapScenes(buildFolder, buildTarget, false);
    }

    #endregion

    #region Web Player

    [MenuItem("File/Build UberStrike/Local/Web Player")]
    public static void BuildWebPlayerLocal()
    {
        BuildWebPlayer(false);
        WriteConfigurationXml(string.Format("{0}/{1}", WebPlayerFolder, ApplicationDataManager.HeaderFilename), BuildType.Dev, WebserviceLocation.Localhost, ChannelType.IPad, true);
        Debug.Log("Finished Web Player Build.");
    }

    [MenuItem("File/Build UberStrike/Local/Web Player (Main Only)")]
    public static void BuildWebPlayerLocalMain()
    {
        BuildWebPlayerMain(BuildType.Dev, WebserviceLocation.Localhost);
    }

    [MenuItem("File/Build UberStrike/Internal Dev/Web Player")]
    public static void BuildWebPlayerDev()
    {
        BuildWebPlayer();
        WriteConfigurationXml(string.Format("{0}/{1}", WebPlayerFolder, ApplicationDataManager.HeaderFilename), BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.IPad);
        Debug.Log("Finished Web Player Build.");
    }

    [MenuItem("File/Build UberStrike/External QA/Web Player")]
    public static void BuildWebPlayerExternalQA()
    {
        BuildWebPlayer();
        WriteConfigurationXml(string.Format("{0}/{1}", WebPlayerFolder, ApplicationDataManager.HeaderFilename), BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.IPad);
        Debug.Log("Finished Web Player Build.");
    }

    [MenuItem("File/Build UberStrike/Production/Web Player")]
    public static void BuildWebPlayerProduction()
    {
        BuildWebPlayerMain(BuildType.Prod, WebserviceLocation.Production);
    }

    [MenuItem("File/Build UberStrike/Internal Dev/Web Player (Main Only)")]
    public static void BuildWebPlayerDevMain()
    {
        BuildWebPlayerMain(BuildType.Dev, WebserviceLocation.InternalDev);
    }

    [MenuItem("File/Build UberStrike/External QA/Web Player (Main Only)")]
    public static void BuildWebPlayerExternalQAMain()
    {
        BuildWebPlayerMain(BuildType.Staging, WebserviceLocation.ExternalQA);
    }

    [MenuItem("File/Build UberStrike/Production/Web Player (Main Only)")]
    public static void BuildWebPlayerProductionMain()
    {
        BuildWebPlayerMain(BuildType.Prod, WebserviceLocation.Production);
    }

    #endregion

    #region Export Maps

    [MenuItem("File/Build UberStrike/Maps/Monkey Island")]
    public static void BuildMapMI()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[1]);
    }

    [MenuItem("File/Build UberStrike/Maps/Lost Paradise 2")]
    public static void BuildMapLP2()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[2]);
    }

    [MenuItem("File/Build UberStrike/Maps/The Warehouse")]
    public static void BuildMapTW()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[3]);
    }

    [MenuItem("File/Build UberStrike/Maps/Temple of the Raven")]
    public static void BuildMapTOR()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[4]);
    }

    [MenuItem("File/Build UberStrike/Maps/Fort Winter")]
    public static void BuildMapFW()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[5]);
    }

    [MenuItem("File/Build UberStrike/Maps/Gideons Tower")]
    public static void BuildMapGT()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[6]);
    }

    [MenuItem("File/Build UberStrike/Maps/Sky Garden")]
    public static void BuildMapSG()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[7]);
    }

    [MenuItem("File/Build UberStrike/Maps/CuberStrike")]
    public static void BuildMapCS()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[8]);
    }

    [MenuItem("File/Build UberStrike/Maps/Lost Paradise Classic")]
    public static void BuildMapLPC()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[9]);
    }

    [MenuItem("File/Build UberStrike/Maps/Spaceport Alpha")]
    public static void BuildMapSPA()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, MapsToExport[10]);
    }


    [MenuItem("File/Build UberStrike/Maps/Spaceship")]
    public static void BuildMapSS()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, "LevelSpaceship");
    }

    [MenuItem("File/Build UberStrike/Maps/Latest")]
    public static void BuildMapLatest()
    {
        PrepareBuildFolder(Application.dataPath + "/../Latest/Maps");
        BuildMapScene(Application.dataPath + "/../Latest/Maps", BuildTarget.WebGL, "Latest");
    }

    #endregion

    #region Build & Export Methods

    public static void BuildWebPlayer(bool enableLevelHashing = true, bool buildMaps = true)
    {
        PrepareBuildFolder(WebPlayerFolder);

        BuildWebGLPlayer();
        if (buildMaps) BuildMapScenes(WebPlayerFolder, BuildTarget.WebGL, enableLevelHashing);
    }

    public static void BuildWebPlayerMain(BuildType buildType, WebserviceLocation wsLocation)
    {
        PrepareBuildFolder(WebPlayerFolder);

        BuildWebGLPlayer();

        WriteConfigurationXml(string.Format("{0}/{1}", WebPlayerFolder, ApplicationDataManager.HeaderFilename), buildType, wsLocation, ChannelType.IPad);

        Debug.Log("Finished Web Player Build.");
    }

    // Single-player WebGL build: Latest baked as the entry scene, no header bundle
    // download (it never completes on iOS Safari). Maps still load from the CDN.
    private static void BuildWebGLPlayer()
    {
        // linux editor encodes webgl audio (aac) with ffmpeg. no ffmpeg = every clip dropped, silent build
        if (Application.platform == RuntimePlatform.LinuxEditor && !HasFfmpegOnPath())
        {
            FailWebGLAudio("ffmpeg not found on PATH. Linux editor needs it to encode WebGL audio (AAC). Install ffmpeg, restart Unity, reimport Assets/Audio.");
            return;
        }

        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.decompressionFallback = true;

        var buildResult = BuildPlayer(
            new string[]
            {
                SceneFolder + MainScene + ".unity",
                SceneFolder + SpaceshipScene + ".unity",
            },
            WebPlayerFolder,
            BuildTarget.WebGL,
            BuildOptions.None);

        if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.LogError("BuildPlayer failed: " + buildResult.summary.result);
            return;
        }
    }

    private static bool HasFfmpegOnPath()
    {
        string path = System.Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (string dir in path.Split(Path.PathSeparator))
        {
            if (dir.Length > 0 && File.Exists(Path.Combine(dir, "ffmpeg")))
            {
                return true;
            }
        }
        return false;
    }

    private static void FailWebGLAudio(string message)
    {
        Debug.LogError(message);
        if (Application.isBatchMode)
        {
            EditorApplication.Exit(1);
        }
        throw new System.Exception(message);
    }

    private static UnityEditor.Build.Reporting.BuildReport BuildPlayer(string[] scenes, string path, BuildTarget buildTarget, BuildOptions buildOptions)
    {
        bool stripEngineCode = PlayerSettings.stripEngineCode;
        if (buildTarget == BuildTarget.WebGL)
        {
            PlayerSettings.stripEngineCode = false;
        }

        var buildResult = BuildPipeline.BuildPlayer(scenes, path, buildTarget, buildOptions);
        PlayerSettings.stripEngineCode = stripEngineCode;
        if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
        return buildResult;
    }

    private static void BuildSplashPlayer(string buildFolder, BuildTarget buildTarget)
    {
        string scenename = string.Empty;
        string filename = string.Empty;

        // Setup the correct output filename
        switch (buildTarget)
        {
            case BuildTarget.StandaloneWindows:
            case BuildTarget.StandaloneWindows64:
                filename = ApplicationDataManager.StandaloneFilename + ".exe";
                scenename = SplashScene;
                break;
            case BuildTarget.StandaloneOSXIntel:
                filename = ApplicationDataManager.StandaloneFilename + ".app";
                scenename = SplashScene;
                break;
            case BuildTarget.WebGL:
                // Not used by the current pipeline (WebGL builds go straight to
                // WebPlayerFolder); must NOT use HeaderFilename (config XML name).
                filename = "WebPlayer";
                scenename = SplashSceneWeb;
                break;
        }

        // the Easy Anti-Cheat build has no debugger or profiler port (cheats, Windows Firewall question on every start)
        var buildOptions = buildTarget == BuildTarget.StandaloneWindows64
            ? BuildOptions.None
            : BuildOptions.ConnectWithProfiler | BuildOptions.Development | BuildOptions.AllowDebugging;
        var buildResult = BuildPlayer(new string[] { SceneFolder + scenename + ".unity" }, string.Format("{0}/{1}", buildFolder, filename), buildTarget, buildOptions);
        if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.LogError("BuildPlayer failed: " + buildResult.summary.result);
            return;
        }
    }

    private static void BuildMainPlayer(string buildFolder, BuildTarget buildTarget, BuildOptions buildOptions = BuildOptions.None)
    {
        string filename = string.Empty;

        // Setup the correct output filename
        switch (buildTarget)
        {
            case BuildTarget.StandaloneWindows:
            case BuildTarget.StandaloneWindows64:
                filename = ApplicationDataManager.StandaloneFilename + ".exe";
                break;
            case BuildTarget.StandaloneOSXIntel:
                filename = ApplicationDataManager.StandaloneFilename + ".app";
                break;
            case BuildTarget.WebGL:
                // Not used by the current pipeline (WebGL builds go straight to
                // WebPlayerFolder); must NOT use HeaderFilename (config XML name).
                filename = "WebPlayer";
                break;
        }

        var buildResult = BuildPlayer(new string[] { SceneFolder + MainScene + ".unity", SceneFolder + SpaceshipScene + ".unity" }, string.Format("{0}/{1}", buildFolder, filename), buildTarget, buildOptions);
        if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.LogError("BuildPlayer failed: " + buildResult.summary.result);
            return;
        }
    }

    private static void BuildMainScene(string buildFolder, BuildTarget buildTarget, BuildOptions buildOptions = BuildOptions.BuildAdditionalStreamedScenes)
    {
        string path = string.Empty;

        // Setup the correct output path
        switch (buildTarget)
        {
            case BuildTarget.StandaloneWindows:
            case BuildTarget.StandaloneWindows64:
                path = ApplicationDataManager.StandaloneFilename + "_Data/" + ApplicationDataManager.MainFilename;
                break;
            case BuildTarget.StandaloneOSXIntel:
                path = ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/" + ApplicationDataManager.MainFilename;
                break;
            case BuildTarget.WebGL:
                path = ApplicationDataManager.MainFilename;
                break;
            case BuildTarget.Android:
                path = ApplicationDataManager.StandaloneFilename + ".apk";
                break;
        }

        var buildResult = BuildPlayer(new string[] { SceneFolder + MainScene + ".unity", SceneFolder + SpaceshipScene + ".unity" }, string.Format("{0}/{1}.unity3d", buildFolder, path), buildTarget, buildOptions);
        if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.LogError("BuildPlayer failed: " + buildResult.summary.result);
            return;
        }
    }

    private static void BuildMapScenes(string buildFolder, BuildTarget buildTarget, bool enableLevelHashing = true)
    {
        string path = string.Empty;
        string mapTypeSuffix = string.Empty;
        // Setup the correct output path
        switch (buildTarget)
        {
            case BuildTarget.StandaloneWindows:
            case BuildTarget.StandaloneWindows64:
                path = ApplicationDataManager.StandaloneFilename + "_Data/";
                mapTypeSuffix = "HD";
                break;
            case BuildTarget.StandaloneOSXIntel:
                path = ApplicationDataManager.StandaloneFilename + ".app/Contents/Data/";
                mapTypeSuffix = "HD";
                break;
            default:
                mapTypeSuffix = "SD";
                break;
        }

        // Build Level scenes
        foreach (var map in MapsToExport)
        {
            UnityEngine.Object obj = AssetDatabase.LoadAssetAtPath(SceneFolder + map.Value + ".unity", typeof(UnityEngine.Object));
            if (obj != null)
            {
                Debug.Log("Build Map: " + map.Value);
                var buildResult = BuildPlayer(new string[] { SceneFolder + map.Value + ".unity" }, string.Format("{0}/{1}.unity3d", buildFolder, path + map.Value), buildTarget, BuildOptions.BuildAdditionalStreamedScenes);

                if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                {
                    Debug.LogError("BuildPlayer failed: " + buildResult.summary.result);
                }
                else
                {
                    if (enableLevelHashing)
                    {
                        string hash = CreateMd5Checksum(SceneFolder + map.Value + ".unity");

                        string mapAssetBundleName = string.Format("{0}/{1}Map-{2:00}-{3}-{4}.unity3d", buildFolder, path, map.Key, hash, mapTypeSuffix);
                        Debug.Log("Built Map AssetBundle. Filename=" + mapAssetBundleName);
                        File.Move(string.Format("{0}/{1}.unity3d", buildFolder, path + map.Value), mapAssetBundleName);
                    }
                    else
                    {
                        string levelPath = string.Format("{0}/{1}.unity3d", buildFolder, path + map.Value);
                        Debug.Log("Built Non-Hashed level at: " + levelPath);
                    }
                }
            }
            else
            {
                Debug.LogWarning("BuildPlayer Error: Map not found with name = " + map.Value);
            }
        }
    }

    private static void BuildMapScene(string buildFolder, BuildTarget buildTarget, string sceneName)
    {
        UnityEngine.Object obj = AssetDatabase.LoadAssetAtPath(SceneFolder + sceneName + ".unity", typeof(UnityEngine.Object));

        if (obj != null)
        {
            Debug.Log("Build Map: " + sceneName);
            var buildResult = BuildPlayer(new string[] { SceneFolder + sceneName + ".unity" }, string.Format("{0}/{1}.unity3d", buildFolder, sceneName), buildTarget, BuildOptions.BuildAdditionalStreamedScenes);

            if (buildResult.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.LogError("BuildPlayer failed: " + buildResult.summary.result);
            }
            else
            {
                Debug.Log("Built level at: " + string.Format("{0}/{1}.unity3d", buildFolder, sceneName));
            }
        }
        else
        {
            Debug.LogWarning("BuildPlayer Error: Map not found with name = " + sceneName);
        }
    }

    #endregion

    #region Helper Methods

    private static void PrepareBuildFolder(string exportFolder)
    {
        if (!Directory.Exists(Application.dataPath + "/../Latest")) Directory.CreateDirectory(Application.dataPath + "/../Latest");
        if (Directory.Exists(exportFolder)) FileUtil.DeleteFileOrDirectory(exportFolder);
        Directory.CreateDirectory(exportFolder);
    }

    private static void PrepareiOSBuildFolder(string exportFolder)
    {
        //if (Directory.Exists(exportFolder)) FileUtil.DeleteFileOrDirectory(exportFolder);
        if (!Directory.Exists(exportFolder))
            Directory.CreateDirectory(exportFolder);
    }

    #region Create Local Configuration XML

    [MenuItem("File/Create Editor Configuration Xml/Local/Mac App Store")]
    private static void CreateConfigurationXmlLocalMAS() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.MacAppStore); }

    [MenuItem("File/Create Editor Configuration Xml/Local/OSX Standalone")]
    private static void CreateConfigurationXmlLocalOSX() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.OSXStandalone); }

    [MenuItem("File/Create Editor Configuration Xml/Local/Web Facebook")]
    private static void CreateConfigurationXmlLocalFacebook() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.WebFacebook); }

    [MenuItem("File/Create Editor Configuration Xml/Local/Web Kongregate")]
    private static void CreateConfigurationXmlLocalKongregate() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.Kongregate); }

    [MenuItem("File/Create Editor Configuration Xml/Local/Web Portal")]
    private static void CreateConfigurationXmlLocalPortal() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.WebPortal); }

    [MenuItem("File/Create Editor Configuration Xml/Local/Windows Standalone")]
    private static void CreateConfigurationXmlLocalWindows() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.WindowsStandalone); }

    [MenuItem("File/Create Editor Configuration Xml/Local/iOS")]
    private static void CreateConfigurationXmlLocaliOS() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.Localhost, ChannelType.IPad); }

    #endregion

    #region Create Dev Configuration XML

    [MenuItem("File/Create Editor Configuration Xml/Internal Dev/Mac App Store")]
    private static void CreateConfigurationXmlInternalDevMAS() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.MacAppStore); }

    [MenuItem("File/Create Editor Configuration Xml/Internal Dev/OSX Standalone")]
    private static void CreateConfigurationXmlInternalDevOSX() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.OSXStandalone); }

    [MenuItem("File/Create Editor Configuration Xml/Internal Dev/Web Facebook")]
    private static void CreateConfigurationXmlInternalDevFacebook() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.WebFacebook); }

    [MenuItem("File/Create Editor Configuration Xml/Internal Dev/Web Kongregate")]
    private static void CreateConfigurationXmlInternalDevKongregate() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.Kongregate); }

    [MenuItem("File/Create Editor Configuration Xml/Internal Dev/Web Portal")]
    private static void CreateConfigurationXmlInternalDevPortal() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.WebPortal); }

    [MenuItem("File/Create Editor Configuration Xml/Internal Dev/Windows Standalone")]
    private static void CreateConfigurationXmlInternalDevWindows() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.WindowsStandalone); }

    [MenuItem("File/Create Editor Configuration Xml/Internal Dev/Android")]
    private static void CreateConfigurationXmlInternalDevAndroid() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.Android); }

    [MenuItem("File/Create Editor Configuration Xml/Internal Dev/iOS")]
    private static void CreateConfigurationXmlInternalDeviOS() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Dev, WebserviceLocation.InternalDev, ChannelType.IPad); }

    #endregion

    #region Create External QA Configuration XML

    [MenuItem("File/Create Editor Configuration Xml/External QA/Mac App Store")]
    private static void CreateConfigurationXmlExternalQAMAS() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.MacAppStore); }

    [MenuItem("File/Create Editor Configuration Xml/External QA/OSX Standalone")]
    private static void CreateConfigurationXmlExternalQAOSX() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.OSXStandalone); }

    [MenuItem("File/Create Editor Configuration Xml/External QA/Web Facebook")]
    private static void CreateConfigurationXmlExternalQAFacebook() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.WebFacebook); }

    [MenuItem("File/Create Editor Configuration Xml/External QA/Web Portal")]
    private static void CreateConfigurationXmlExternalQAPortal() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.WebPortal); }

    [MenuItem("File/Create Editor Configuration Xml/External QA/Windows Standalone")]
    private static void CreateConfigurationXmlExternalQAWindows() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.WindowsStandalone); }

    [MenuItem("File/Create Editor Configuration Xml/External QA/iOS")]
    private static void CreateConfigurationXmlExternalQAiOS() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Staging, WebserviceLocation.ExternalQA, ChannelType.IPad); }

    #endregion

    #region Create Prod Configuration XML

    [MenuItem("File/Create Editor Configuration Xml/Production/Mac App Store")]
    private static void CreateConfigurationXmlProductionMAS() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.MacAppStore); }

    [MenuItem("File/Create Editor Configuration Xml/Production/OSX Standalone")]
    private static void CreateConfigurationXmlProductionOSX() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.OSXStandalone); }

    [MenuItem("File/Create Editor Configuration Xml/Production/Web Facebook")]
    private static void CreateConfigurationXmlProductionFacebook() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.WebFacebook); }

    [MenuItem("File/Create Editor Configuration Xml/Production/Web Portal")]
    private static void CreateConfigurationXmlProductionPortal() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.WebPortal); }

    [MenuItem("File/Create Editor Configuration Xml/Production/Windows Standalone")]
    private static void CreateConfigurationXmlProductionWindows() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.WindowsStandalone); }

    [MenuItem("File/Create Editor Configuration Xml/Production/iOS")]
    private static void CreateConfigurationXmlProductioniOS() { WriteConfigurationXml(Application.dataPath + "/../EditorConfiguration.xml", BuildType.Prod, WebserviceLocation.Production, ChannelType.IPad); }

    #endregion

    private static void WriteConfigurationXml(string path, BuildType buildType, WebserviceLocation webserviceLocation, ChannelType channelType, bool runLocally = false)
    {
        WriteConfigurationXml(new ClientConfiguration()
        {
            BuildType = buildType,
            DebugLevel = DebugLevel.Debug,
            Version = ResolveShortVersion(),
            BuildVersion = ApplicationDataManager.ResolveBuildVersion(),
            WebServiceBaseUrl = GetWebserviceBaseUrl(webserviceLocation),
            ContentBaseUrl = GetContentBaseUrl(webserviceLocation),
            ChannelType = channelType,
            IsLocalWebplayer = runLocally
        }, path);
    }

    public static void WriteConfigurationXml(ClientConfiguration clientConfiguration, string configurationXmlFilePath)
    {
        if (!string.IsNullOrEmpty(configurationXmlFilePath) &&
        configurationXmlFilePath.ToLower().Contains(".xml"))
        {
            XmlWriter xml = XmlWriter.Create(configurationXmlFilePath, new XmlWriterSettings() { Indent = true, NewLineOnAttributes = true, Encoding = Encoding.ASCII });

            try
            {
                xml.WriteStartDocument();

                xml.WriteStartElement("UberStrike");
                xml.WriteStartElement("Application");

                xml.WriteAttributeString("BuildType", clientConfiguration.BuildType.ToString());
                xml.WriteAttributeString("DebugLevel", clientConfiguration.DebugLevel.ToString());
                xml.WriteAttributeString("Version", clientConfiguration.Version);
                if (!string.IsNullOrEmpty(clientConfiguration.BuildVersion))
                    xml.WriteAttributeString("BuildVersion", clientConfiguration.BuildVersion);
                xml.WriteAttributeString("WebServiceBaseUrl", clientConfiguration.WebServiceBaseUrl);
                xml.WriteAttributeString("ContentBaseUrl", clientConfiguration.ContentBaseUrl);
                xml.WriteAttributeString("ChannelType", clientConfiguration.ChannelType.ToString());
                if (clientConfiguration.IsLocalWebplayer)
                    xml.WriteAttributeString("LocalWebplayer", true.ToString());

                xml.WriteEndElement();
                xml.WriteEndElement();

                xml.WriteEndDocument();
            }
            finally
            {
                xml.Flush();
                xml.Close();
            }
        }
        else
        {
            Debug.LogError("Invalid url supplied for the Configuration XML file.\n'" + configurationXmlFilePath + "'");
        }
    }

    public static string ResolveShortVersion()
    {
        // 4.3.8-main.5.<commit>, on a git tag 4.3.8.<commit>
        return string.Join(".", ApplicationDataManager.ResolveBuildVersion().Split('.', '-').Take(3));
    }

    private static string CreateMd5Checksum(string filename)
    {
        StringBuilder sBuilder = new StringBuilder();
        FileStream stream = File.OpenRead(filename);

        System.Security.Cryptography.MD5CryptoServiceProvider x = new System.Security.Cryptography.MD5CryptoServiceProvider();

        try
        {
            byte[] data = x.ComputeHash(stream);

            // create a hexadecimal string
            for (int i = 0; i < data.Length; i++)
                sBuilder.Append(data[i].ToString("x2"));
        }
        finally
        {
            stream.Close();
        }

        return sBuilder.ToString();
    }

    public static string GetContentBaseUrl(WebserviceLocation location)
    {
        switch (location)
        {
            case WebserviceLocation.Production:
                return BaseContentUrlProduction;
            case WebserviceLocation.ExternalQA:
                return BaseContentUrlExternalQA;
            case WebserviceLocation.InternalDev:
                return BaseContentUrlInternalDev;
            case WebserviceLocation.Localhost:
                return BaseContentUrlInternalDev;
            default:
                return BaseContentUrlProduction;
        }
    }

    public static string GetWebserviceBaseUrl(WebserviceLocation location)
    {
        switch (location)
        {
            case WebserviceLocation.Production:
                return BaseWebServiceUrlProduction;
            case WebserviceLocation.ExternalQA:
                return BaseWebServiceUrlExternalQA;
            case WebserviceLocation.InternalDev:
                return BaseWebServiceUrlInternalDev;
            case WebserviceLocation.Localhost:
                return BaseWebServiceUrlLocalhost;
            default:
                return BaseWebServiceUrlProduction;
        }
    }

    #endregion
}
