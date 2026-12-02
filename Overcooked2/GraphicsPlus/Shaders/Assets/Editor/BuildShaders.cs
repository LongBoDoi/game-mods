using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the Graphics Plus shaders into one asset bundle per platform the game runs on, in
/// ../Bundles (next to this Unity project): mac/graphicsplus-shaders and
/// windows/graphicsplus-shaders. GraphicsPlus.dll carries both and loads the one for the
/// platform it runs on. Run by build-shaders.sh with Unity 2017.4.8f1, the game's own version:
///   Unity -batchmode -quit -projectPath Shaders -executeMethod BuildShaders.Build
/// </summary>
public static class BuildShaders
{
    private const string Bundle = "graphicsplus-shaders";

    public static void Build()
    {
        string[] shaders = Directory.GetFiles("Assets/GraphicsPlus", "*.shader", SearchOption.AllDirectories);
        for (int i = 0; i < shaders.Length; i++) shaders[i] = shaders[i].Replace('\\', '/');
        var builds = new[] { new AssetBundleBuild { assetBundleName = Bundle, assetNames = shaders } };
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Bundles"));

        // The graphics APIs the game itself uses on each platform.
        One(builds, root, "mac", BuildTarget.StandaloneOSX,
            new[] { GraphicsDeviceType.OpenGLCore, GraphicsDeviceType.Metal });
        One(builds, root, "windows", BuildTarget.StandaloneWindows64,
            new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.OpenGLCore });
        Debug.Log("GRAPHICSPLUS BUILT " + shaders.Length + " shaders into " + root);
    }

    private static void One(AssetBundleBuild[] builds, string root, string name, BuildTarget target, GraphicsDeviceType[] apis)
    {
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, apis);
        string dir = Path.Combine(root, name);
        Directory.CreateDirectory(dir);
        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(dir, builds,
            BuildAssetBundleOptions.DeterministicAssetBundle | BuildAssetBundleOptions.ChunkBasedCompression, target);
        if (manifest == null) throw new System.Exception("Could not build the " + name + " shaders");
        // Only the bundle is needed; the manifests Unity writes beside it are not.
        foreach (string file in Directory.GetFiles(dir))
            if (Path.GetFileName(file) != Bundle) File.Delete(file);
        Debug.Log("GRAPHICSPLUS " + name + ": " + new FileInfo(Path.Combine(dir, Bundle)).Length + " bytes");
    }
}
