using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

[InitializeOnLoad]
internal static class CodexChefRepair
{
    private const string Folder = "Assets/HUsama/Characters/ChefModel/";
    private const string Target = Folder + "chef-woman-rigged.fbx";
    private const string Logs = "Logs/ChefRepair/";

    static CodexChefRepair()
    {
        EditorApplication.update += Watch;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    private static void Watch()
    {
        string request = Logs + "request";
        if (EditorApplication.isUpdating || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request))
            return;
        try
        {
            var mode = File.ReadAllText(request).Trim();
            File.Delete(request);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (mode == "finale")
            {
                SessionState.SetBool("CodexChefRepairFinale", true);
                SessionState.SetBool("CodexChefRepairRestore", true);
                var start = EditorSceneManager.playModeStartScene;
                SessionState.SetString("CodexChefRepairStartScene", AssetDatabase.GetAssetPath(start));
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                    "Assets/Cake Maker/Christmas Cake Making/Scenes/CodexChefReview.unity");
                SessionState.SetBool("KitchenSet.ServingChefPreview", true);
                EditorApplication.EnterPlaymode();
                return;
            }
            bool diagnostic = mode == "initial";
            Compare(Target, mode + "-optimized", diagnostic);
            if (diagnostic) Compare(Folder + "CodexChefOriginal.fbx", mode + "-source", true);
            File.WriteAllText(Logs + mode + ".done", "Complete");
        }
        catch (Exception e)
        {
            File.WriteAllText(Logs + "error.txt", e.ToString());
        }
    }

    private static void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool("CodexChefRepairRestore", false))
        {
            string path = SessionState.GetString("CodexChefRepairStartScene", "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.SetBool("CodexChefRepairRestore", false);
        }
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CodexChefRepairFinale", false))
            return;
        Application.runInBackground = true;
        var finish = EditorApplication.timeSinceStartup + 45.0;
        var observed = new System.Collections.Generic.HashSet<string>();
        void Track()
        {
            EditorApplication.QueuePlayerLoopUpdate();
            var p = Object.FindFirstObjectByType<CakeFinalPresentation>();
            var rig = Object.FindFirstObjectByType<ServingChefRig>();
            if (rig != null)
            {
                var animator = rig.GetComponent<Animator>();
                var active = animator.GetCurrentAnimatorStateInfo(0);
                foreach (string name in new[] { "Walk", "Idle", "Beckon" })
                    if (active.IsName("Base Layer." + name)) observed.Add(name);
            }
            if (p != null && p.Photograph != null)
            {
                File.WriteAllBytes(Logs + "Finale-repaired.png", p.Photograph.EncodeToPNG());
                File.WriteAllText(Logs + "Finale-results.txt",
                    "Runtime material: " + rig.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.name +
                    "\nStates: " + string.Join(", ", observed) + "\n" + RigPath(rig.transform));
            }
            else if (EditorApplication.timeSinceStartup < finish)
            {
                return;
            }
            if (p == null || p.Photograph == null)
                File.WriteAllText(Logs + "runtime-timeout.txt", $"Finale active={p != null}, time={Time.time}, states={string.Join(",", observed)}");
            SessionState.SetBool("CodexChefRepairFinale", false);
            EditorApplication.update -= Track;
            EditorApplication.ExitPlaymode();
        }
        EditorApplication.update += Track;
    }

    private static string RigPath(Transform node)
    {
        string path = node.name;
        while (node.parent != null)
        {
            node = node.parent;
            path = node.name + " > " + path;
        }
        return path;
    }

    private static void Compare(string path, string name, bool diagnostic)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var model = Object.Instantiate(prefab);
        var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
        var source = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Chef Wardrobe.mat");
        var mesh = renderer.sharedMesh;
        File.WriteAllText(Logs + name + "-mesh.txt",
            $"Vertices={mesh.vertexCount}, triangles={mesh.GetIndexCount(0)/3}, uv2={mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)}, color={mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)}, humanoid={model.GetComponent<Animator>().avatar.isHuman}, shaderErrors={ShaderUtil.ShaderHasError(source.shader)}");
        var plain = new Material(Shader.Find("Standard"));
        var unlit = new Material(Shader.Find("Unlit/Texture"));
        var noBump = new Material(source);
        var wardrobe = new Material(source);
        noBump.SetFloat("_BumpScale", 0f);
        unlit.mainTexture = source.mainTexture;
        wardrobe.EnableKeyword("_CHEF_OUTFIT");
        wardrobe.EnableKeyword("_CHEF_CAP");
        wardrobe.SetFloat("_OutfitBlend", 1);
        wardrobe.SetFloat("_CapBlend", 1);
        wardrobe.SetColor("_OutfitTint", new Color(.12f,.47f,.68f));
        wardrobe.SetColor("_CapTint", new Color(.81f,.22f,.17f));
        var preview = new PreviewRenderUtility();
        var graph = PlayableGraph.Create();
        try
        {
            preview.AddSingleGO(model);
            var animator = model.GetComponent<Animator>();
            animator.applyRootMotion = false;
            var walk = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(x => x.name == "walk");
            var motion = AnimationClipPlayable.Create(graph, walk);
            motion.SetApplyFootIK(false);
            var output = AnimationPlayableOutput.Create(graph, "Chef", animator);
            output.SetSourcePlayable(motion);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            SetPose(graph, motion, .29);
            Vector3 center = renderer.bounds.center;
            var camera = preview.camera;
            camera.orthographic = true;
            camera.orthographicSize = diagnostic ? 4.25f : 4.90f;
            camera.transform.position = new Vector3(center.x, center.y - .36f, center.z + 20f);
            camera.transform.rotation = Quaternion.LookRotation(Vector3.back);
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 50f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.52f,.57f,.61f);
            preview.ambientColor = new Color(.56f,.59f,.63f);
            preview.lights[0].intensity = 1.05f;
            preview.lights[0].transform.rotation = Quaternion.Euler(34,-150,0);
            preview.lights[1].intensity = .55f;
            preview.lights[1].transform.rotation = Quaternion.Euler(8,125,0);
            Render(preview, renderer, source, name + "-lit");
            if (diagnostic)
            {
                Render(preview, renderer, unlit, name + "-unlit");
                Render(preview, renderer, plain, name + "-plain");
                Render(preview, renderer, noBump, name + "-flat");
            }
            else
            {
                Render(preview, renderer, wardrobe, name + "-wardrobe");
                SetPose(graph, motion, .69);
                camera.transform.position += new Vector3(7,0,-4);
                camera.transform.LookAt(new Vector3(center.x,center.y - .36f,center.z));
                Render(preview, renderer, source, name + "-turn");
            }
        }
        finally
        {
            graph.Destroy();
            preview.Cleanup();
            Object.DestroyImmediate(plain);
            Object.DestroyImmediate(unlit);
            Object.DestroyImmediate(noBump);
            Object.DestroyImmediate(wardrobe);
        }
    }

    private static void SetPose(PlayableGraph graph, AnimationClipPlayable motion, double time)
    {
        motion.SetTime(time);
        graph.Evaluate(0);
    }

    private static void Render(PreviewRenderUtility preview, SkinnedMeshRenderer renderer, Material material, string name)
    {
        renderer.sharedMaterial = material;
        renderer.updateWhenOffscreen = true;
        preview.BeginStaticPreview(new Rect(0,0,650,900));
        preview.Render();
        var image = preview.EndStaticPreview();
        File.WriteAllBytes(Logs + name + ".png", image.EncodeToPNG());
        Object.DestroyImmediate(image);
    }
}
