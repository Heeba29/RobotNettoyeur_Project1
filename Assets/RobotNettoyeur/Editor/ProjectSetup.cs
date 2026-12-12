#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RobotNettoyeur.EditorTools
{
    /// <summary>Crée la scène Assets/Scenes/RobotNettoyeur.unity au premier chargement du projet.</summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/RobotNettoyeur.unity";

        static ProjectSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath)) CreateScene();
        }

        [MenuItem("Robot Nettoyeur/Créer et ouvrir la scène")]
        public static void CreateScene()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Simulation").AddComponent<SimulationManager>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[RobotNettoyeur] Scène créée : " + ScenePath + " - appuyez sur Play.");
        }
    }

    /// <summary>Réglages d'import des FBX : lisibles (MeshCollider), sans caméras/lumières/animations.</summary>
    public class FbxImportSettings : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').StartsWith("Assets/Resources/Models/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.isReadable = true;
            mi.addCollider = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.useFileScale = true;
            mi.generateSecondaryUV = false;
        }
    }
}
#endif
