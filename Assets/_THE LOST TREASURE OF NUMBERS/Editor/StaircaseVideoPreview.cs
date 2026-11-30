using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;
using System.Linq;

public static class StaircaseVideoPreview
{
    [MenuItem("Tools/Scene 6/Render Decoration Video Preview %&v")]
    public static void Render()
    {
        if (EditorApplication.isPlaying) return;
        Scene preview = EditorSceneManager.NewPreviewScene();
        GameObject copy = null;
        RenderTexture target = null;
        Texture2D frame = null;
        var ambientMode = RenderSettings.ambientMode;
        Color ambient = RenderSettings.ambientLight;
        float reflection = RenderSettings.reflectionIntensity;
        try
        {
            var source = SceneManager.GetActiveScene().GetRootGameObjects();
            var architecture = source.SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .First(t => t.name == "Sun_Stair_Arch");
            var environment = architecture.root.gameObject;
            copy = Object.Instantiate(environment);
            copy.name = "Architecture Preview";
            SceneManager.MoveGameObjectToScene(copy, preview);
            copy.transform.position = environment.transform.position;
            copy.transform.rotation = environment.transform.rotation;
            copy.transform.localScale = environment.transform.lossyScale;
            copy.SetActive(true);
            foreach (ParticleSystem particles in copy.GetComponentsInChildren<ParticleSystem>(true))
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (Animator animator in copy.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            var lights = source.First(g => g.name == "S6_StairLights");
            var lightCopy = Object.Instantiate(lights);
            SceneManager.MoveGameObjectToScene(lightCopy, preview);
            lightCopy.SetActive(false);
            var mood = lightCopy.GetComponent<StaircaseLightingMood>();
            if (mood != null) Object.DestroyImmediate(mood);
            var decoration = lightCopy.GetComponent<StaircaseDecoration>();
            if (decoration == null) decoration = lightCopy.AddComponent<StaircaseDecoration>();
            decoration.originalDrum = null;
            decoration.statueSource = architecture.Find("Statue_arch").GetComponent<MeshFilter>();
            lightCopy.SetActive(true);
            // Explicit invocation is needed for a regular MonoBehaviour in an editor preview.
            decoration.SendMessage("OnEnable");
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.38f, 0.26f);
            RenderSettings.reflectionIntensity = 0.25f;
            var cameraObject = new GameObject("Preview Camera");
            SceneManager.MoveGameObjectToScene(cameraObject, preview);
            var camera = cameraObject.AddComponent<Camera>();
            camera.scene = preview;
            camera.fieldOfView = 53f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.045f, 0.025f, 0.012f);
            target = new RenderTexture(960, 540, 24);
            camera.targetTexture = target;
            frame = new Texture2D(960, 540, TextureFormat.RGB24, false);
            string folder = Path.Combine(Path.GetTempPath(), "StaircaseDecorationPreview");
            Directory.CreateDirectory(folder);
            for (int i = 0; i < 90; i++)
            {
                float t = i / 89f;
                camera.transform.position = new Vector3(Mathf.Lerp(0.6f, -0.6f, t), 3.1f, Mathf.Lerp(-139.5f, -142f, t));
                camera.transform.LookAt(new Vector3(-0.195f, 3.2f, -151f));
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                frame.Apply();
                File.WriteAllBytes(Path.Combine(folder, i.ToString("D3") + ".jpg"), frame.EncodeToJPG(90));
            }
            Debug.Log("Decoration video frames ready: " + folder);
        }
        finally
        {
            RenderTexture.active = null;
            EditorSceneManager.ClosePreviewScene(preview);
            if (target != null) { target.Release(); Object.DestroyImmediate(target); }
            if (frame != null) Object.DestroyImmediate(frame);
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambient;
            RenderSettings.reflectionIntensity = reflection;
        }
    }
}


