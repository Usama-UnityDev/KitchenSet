using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class CakeFinaleSetup
{
    private const string ModelPath = "Assets/HUsama/Characters/ServingChef/Resources/KitchenServingChef.dae";
    private const string Folder = "Assets/HUsama/Characters/ServingChef/Animation";
    private const string ScenePath = "Assets/Cake Maker/Christmas Cake Making/Scenes/CakeMaking.unity";
    private const string Report = "Temp/CakeFinaleSetup.txt";
    private const float ChefHeight = 16.9f;

    [MenuItem("Tools/Cake Maker/Author Recipe 5 Scene")]
    public static void Setup()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("The Author action runs in Edit Mode.");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || scene.isDirty)
            throw new InvalidOperationException("Open the saved CakeMaking scene before authoring.");
        var presentation = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<CakeFinalPresentation>(true)).Single();
        var recipe = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Recipe4Controller>(true)).Single();
        if (presentation.transform.Find("BG") != null)
            throw new InvalidOperationException("The scene has already been authored.");

        Selection.activeObject = null;
        File.WriteAllText(Report, "Started\n");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder).Replace('\\', '/'), "Animation");
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Scene previewScene = EditorSceneManager.NewPreviewScene();
        GameObject preview = (GameObject)PrefabUtility.InstantiatePrefab(model, previewScene);
        var pose = new PoseAuthor(preview.GetComponent<Animator>());
        AnimationClip walk = pose.Bake("Walk", 0.78f, true);
        AnimationClip idle = pose.Bake("Idle", 2.4f, true);
        AnimationClip beckon = pose.Bake("Beckon", 1.7f, false);
        ValidateMotion(preview.GetComponent<Animator>(), walk, idle, beckon);
        pose.Dispose();
        EditorSceneManager.ClosePreviewScene(previewScene);

        AnimatorController controller = BuildController(walk, idle, beckon);
        var motionOverrides = new AnimatorOverrideController(controller) { name = "Chef Motion Overrides" };
        var motionAsset = Asset<AnimatorOverrideController>("Chef Motion Overrides.overrideController", () => motionOverrides);

        Transform root = presentation.transform;
        var camera = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Camera>()).Single(x => x.CompareTag("MainCamera"));
        var cameraCanvas = new GameObject("BG", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        cameraCanvas.transform.SetParent(root, false);
        var canvas = cameraCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 2f;
        canvas.sortingOrder = 95;
        var group = cameraCanvas.GetComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        var bg = new GameObject("Serving Kitchen", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
        bg.transform.SetParent(cameraCanvas.transform, false);
        var image = bg.GetComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/ServingKitchen.png");
        image.raycastTarget = false;
        var fitter = bg.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = image.sprite.rect.width / image.sprite.rect.height;

        Transform entrance = Part(root, "Entrance", new Vector3(-21.25f, -8.55f, 0));
        entrance.localRotation = Quaternion.Euler(0f, 106f, 0f);
        Transform stand = Part(root, "Standing Spot", new Vector3(0, -8.5f, 0));
        stand.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Transform travel = Part(root, "Chef Performance", stand.localPosition);
        Transform facing = Part(travel, "Facing", Vector3.zero);
        facing.localRotation = stand.localRotation;

        var chef = (GameObject)PrefabUtility.InstantiatePrefab(model, facing);
        chef.name = "Chef";
        var animator = chef.GetComponent<Animator>();
        animator.runtimeAnimatorController = motionAsset;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Bounds chefBounds = BoundsOf(chef.GetComponentsInChildren<Renderer>(true));
        chef.transform.localScale *= ChefHeight / chefBounds.size.y;
        chefBounds = BoundsOf(chef.GetComponentsInChildren<Renderer>(true));
        chef.transform.position += Vector3.up * (stand.position.y - chefBounds.min.y);

        Shader chefShader = Shader.Find("HUsama/ServingChef");
        foreach (var renderer in chef.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            renderer.sharedMaterials = renderer.sharedMaterials.Select(original =>
                Asset<Material>(original.name + " Finale.mat", () => new Material(chefShader) { mainTexture = original.mainTexture })).ToArray();
            renderer.updateWhenOffscreen = true;
            renderer.sortingOrder = 98;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        using (var author = new PoseAuthor(animator))
            author.SetPose("Idle", 0f);
        foreach (Transform bone in chef.GetComponentsInChildren<Transform>(true))
            PrefabUtility.RecordPrefabInstancePropertyModifications(bone);
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);

        var hand = chef.GetComponentsInChildren<Transform>(true).Single(x => x.name == "Bip01 L Hand");
        var grip = Part(facing, "Plate Grip", Vector3.zero);
        grip.SetPositionAndRotation(hand.position, hand.rotation);
        var rig = chef.AddComponent<ServingChefRig>();
        var rigData = new SerializedObject(rig);
        Assign(rigData, "plateGrip", grip);
        rigData.ApplyModifiedPropertiesWithoutUndo();

        var shadow = Part(travel, "Foot Shadow", new Vector3(0f, 0.06f, 0f)).gameObject.AddComponent<SpriteRenderer>();
        shadow.sprite = Shadow();
        shadow.sortingOrder = 97;
        shadow.transform.localScale = new Vector3(5.8f, 0.95f, 1f);
        shadow.color = new Color(0.25f, 0.13f, 0.19f, 0.41f);

        Transform tray = Part(grip, "Cake and Plate", Vector3.zero);
        tray.rotation = Quaternion.identity;
        var trayMaterial = Asset<Material>("Plated Cake.mat", () => new Material(Shader.Find("HUsama/PresentationSprite")));
        var originalPlate = recipe.transform.Find("Items")?.GetComponentInChildren<SpriteRenderer>(true);
        originalPlate = recipe.GetComponentsInChildren<SpriteRenderer>(true).Single(x => x.name == "plate_31");
        var plate = Part(tray, "Serving Plate", Vector3.zero).gameObject.AddComponent<SpriteRenderer>();
        plate.sprite = originalPlate.sprite;
        plate.sharedMaterial = trayMaterial;
        plate.sortingOrder = 99;
        Bounds plateBounds = CakeToolScreenBounds.VisibleBounds(plate);
        float plateScale = 5.3f / plateBounds.size.x;
        plate.transform.localScale = new Vector3(plateScale, plateScale * 0.44f, plateScale);
        Vector3 plateCenter = grip.position + new Vector3(-0.48f, 0.24f, -0.5f);
        plate.transform.position += plateCenter - CakeToolScreenBounds.VisibleBounds(plate).center;
        plateBounds = CakeToolScreenBounds.VisibleBounds(plate);

        var recipeData = new SerializedObject(recipe);
        var cakeItems = (Transform)recipeData.FindProperty("cakeItems").objectReferenceValue;
        var decoration = recipe.GetComponent<CakeDecorationController>();
        var categories = new SerializedObject(decoration).FindProperty("categories");
        var examples = new Dictionary<SpriteRenderer, Sprite>();
        for (int i = 0; i < categories.arraySize; i++)
        {
            var category = categories.GetArrayElementAtIndex(i);
            var targets = category.FindPropertyRelative("targets");
            var options = category.FindPropertyRelative("options");
            var example = (Sprite)options.GetArrayElementAtIndex(0).objectReferenceValue;
            for (int j = 0; j < targets.arraySize; j++)
                examples[(SpriteRenderer)targets.GetArrayElementAtIndex(j).objectReferenceValue] = example;
        }

        var frosting = recipe.GetComponentInChildren<KnifeDraggable>(true);
        var frostingLayer = frosting == null ? null :
            (SpriteRenderer)new SerializedObject(frosting).FindProperty("cakeLayerRenderer").objectReferenceValue;
        var displays = new List<(SpriteRenderer source, SpriteRenderer display)>();
        Transform platedCake = Part(tray, "Plated Cake Layers", Vector3.zero);
        foreach (Transform child in cakeItems)
            CopyLayers(child, platedCake, true);
        Bounds cakeBounds = BoundsOf(displays.Select(item => item.display).Where(x => x.enabled && x.sprite != null));
        platedCake.localScale = Vector3.one * Mathf.Min(4.46f / cakeBounds.size.x, 3.6f / cakeBounds.size.y);
        cakeBounds = BoundsOf(displays.Select(item => item.display).Where(x => x.enabled && x.sprite != null));
        platedCake.position += new Vector3(plateCenter.x - cakeBounds.center.x,
            plateCenter.y - plateBounds.size.y * 0.17f - cakeBounds.min.y, -0.03f);

        var data = new SerializedObject(presentation);
        Assign(data, "presentationCamera", camera);
        Assign(data, "background", group);
        Assign(data, "chefAnimator", animator);
        Assign(data, "chefTravel", travel);
        Assign(data, "chefFacing", facing);
        Assign(data, "trayPresentation", tray);
        Assign(data, "entrance", entrance);
        Assign(data, "standingSpot", stand);
        Assign(data, "servingPlate", plate);
        data.FindProperty("walkTravel").animationCurveValue = new AnimationCurve(
            new Keyframe(0f, 0f, 0.93f, 0.93f), new Keyframe(0.84f, 0.88f, 1.05f, 1.05f), new Keyframe(1f, 1f, 0f, 0f));
        data.FindProperty("faceAudience").animationCurveValue = AnimationCurve.EaseInOut(0.79f, 0f, 1f, 1f);
        var mapped = data.FindProperty("playerCakeLayers");
        var photoLayers = data.FindProperty("photoCakeLayers");
        mapped.arraySize = photoLayers.arraySize = displays.Count;
        for (int i = 0; i < displays.Count; i++)
        {
            var pair = displays[i];
            var layer = mapped.GetArrayElementAtIndex(i);
            layer.FindPropertyRelative("source").objectReferenceValue = pair.source;
            layer.FindPropertyRelative("display").objectReferenceValue = pair.display;
            layer.FindPropertyRelative("copySelectedSprite").boolValue = examples.ContainsKey(pair.source);
            photoLayers.GetArrayElementAtIndex(i).objectReferenceValue = pair.display;
            File.AppendAllText(Report, $"{pair.source.name}: {pair.source.sprite?.name} preview={pair.display.enabled} selected={examples.ContainsKey(pair.source)}\n");
        }

        var sprinkle = (Sprite)data.FindProperty("sprinkleSprites").GetArrayElementAtIndex(0).objectReferenceValue;
        var cakeRoot = (Transform)recipeData.FindProperty("completedCakeTransform").objectReferenceValue;
        Assign(data, "toppingShower", CreateShower(recipe.transform, cakeRoot, sprinkle));
        data.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Couldn't save CakeMaking.");
        File.AppendAllText(Report, $"Saved {scene.path} with {displays.Count} editable cake layers.\n");
        Selection.activeGameObject = presentation.gameObject;

        void CopyLayers(Transform source, Transform parent, bool ancestorsVisible)
        {
            if (source.GetComponentInChildren<SpriteRenderer>(true) == null)
                return;
            Transform copy = Part(parent, source.name, source.localPosition);
            copy.localRotation = source.localRotation;
            copy.localScale = source.localScale;
            bool visible = ancestorsVisible && source.gameObject.activeSelf;
            if (source.TryGetComponent(out SpriteRenderer sr))
            {
                var display = copy.gameObject.AddComponent<SpriteRenderer>();
                display.enabled = (visible && sr.enabled) || examples.ContainsKey(sr) || sr == frostingLayer;
                display.sprite = examples.TryGetValue(sr, out Sprite example) ? example : sr.sprite;
                display.color = sr.color;
                display.flipX = sr.flipX;
                display.flipY = sr.flipY;
                display.sortingOrder = 100 + sr.sortingOrder;
                display.sharedMaterial = trayMaterial;
                displays.Add((sr, display));
            }
            foreach (Transform child in source)
                CopyLayers(child, copy, visible);
        }
    }

    [MenuItem("Tools/Cake Maker/Inspect Recipe 5 in Edit Mode")]
    public static void Inspect()
    {
        var root = SceneManager.GetActiveScene().GetRootGameObjects().Single(go => go.name == "5th Recipe - Presentation");
        var data = new SerializedObject(root.GetComponent<CakeFinalPresentation>());
        var camera = (Camera)data.FindProperty("presentationCamera").objectReferenceValue;
        var animator = (Animator)data.FindProperty("chefAnimator").objectReferenceValue;
        var chefTravel = (Transform)data.FindProperty("chefTravel").objectReferenceValue;
        var facing = (Transform)data.FindProperty("chefFacing").objectReferenceValue;
        var tray = (Transform)data.FindProperty("trayPresentation").objectReferenceValue;
        var scene = SceneManager.GetActiveScene();
        var aspect = camera.aspect;
        bool wasActive = root.activeSelf;
        var transformStates = root.GetComponentsInChildren<Transform>(true)
            .Select(x => (x, x.localPosition, x.localRotation, x.localScale)).ToArray();
        var rt = RenderTexture.GetTemporary(960, 540, 24);
        var previous = RenderTexture.active;
        var previousTarget = camera.targetTexture;
        var texture = new Texture2D(960, 540, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt;
            camera.aspect = 16f / 9f;
            root.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Render("idle");
            AnimationMode.StartAnimationMode();
            try
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/Beckon.anim"), 0.87f);
                AnimationMode.EndSampling();
                Render("beckon");
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/Walk.anim"), 0.3f);
                AnimationMode.EndSampling();
                chefTravel.localPosition += Vector3.left * 9f;
                facing.rotation = Quaternion.Euler(0f, 106f, 0f);
                tray.rotation = Quaternion.identity;
                Render("walk");
            }
            finally { AnimationMode.StopAnimationMode(); }
        }
        finally
        {
            foreach (var (tr, position, rotation, scale) in transformStates)
            {
                tr.SetLocalPositionAndRotation(position, rotation);
                tr.localScale = scale;
            }
            root.SetActive(wasActive);
            camera.targetTexture = previousTarget;
            camera.aspect = aspect;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(texture);
        }

        void Render(string state)
        {
            camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            texture.Apply();
            File.WriteAllBytes("Temp/Recipe5-" + state + ".png", texture.EncodeToPNG());
        }
    }

    private static AnimatorController BuildController(AnimationClip walk, AnimationClip idle, AnimationClip beckon)
    {
        string path = Folder + "/Cake Finale.controller";
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        var layer = controller.layers[0];
        layer.iKPass = true;
        controller.layers = new[] { layer };
        foreach (string speed in new[] { "Walk Speed", "Idle Speed", "Beckon Speed" })
            controller.AddParameter(new AnimatorControllerParameter
                { name = speed, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        controller.AddParameter("Arrived", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Invite", AnimatorControllerParameterType.Trigger);
        var machine = layer.stateMachine;
        var walkState = Add("Walk", walk, new Vector3(270, 120));
        var idleState = Add("Idle", idle, new Vector3(500, 120));
        var beckonState = Add("Beckon", beckon, new Vector3(740, 120));
        machine.defaultState = walkState;
        Link(walkState, idleState, "Arrived", 0.18f);
        Link(idleState, beckonState, "Invite", 0.13f);
        Link(beckonState, idleState, null, 0.18f);
        EditorUtility.SetDirty(controller);
        return controller;

        AnimatorState Add(string name, AnimationClip motion, Vector3 position)
        {
            var state = machine.AddState(name, position);
            state.speed = 1f;
            state.speedParameter = name + " Speed";
            state.speedParameterActive = true;
            state.motion = motion;
            return state;
        }

        void Link(AnimatorState from, AnimatorState to, string trigger, float seconds)
        {
            var transition = from.AddTransition(to);
            transition.hasFixedDuration = true;
            transition.duration = seconds;
            transition.hasExitTime = trigger == null;
            transition.exitTime = 0.98f;
            if (trigger != null)
                transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }
    }

    private static ParticleSystem CreateShower(Transform recipe, Transform cake, Sprite sprite)
    {
        var part = Part(recipe, "Final Topping Shower", new Vector3(cake.localPosition.x, cake.localPosition.y + 4.1f, cake.localPosition.z));
        var particles = part.gameObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1.5f;
        main.startLifetime = 1.6f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.13f, 0.25f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.45f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        var emission = particles.emission;
        emission.rateOverTime = 32f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(4.5f, 0.04f, 0f);
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = -1.6f;
        var sheet = particles.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.AddSprite(sprite);
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Asset<Material>("Final Toppings.mat", () => new Material(Shader.Find("Sprites/Default")));
        renderer.sortingOrder = 35;
        Transform plane = Part(part, "Topping Landing Plane", Vector3.down * 1.55f);
        var collision = particles.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.Planes;
        collision.SetPlane(0, plane);
        collision.bounce = 0f;
        collision.dampen = 1f;
        collision.lifetimeLoss = 0f;
        part.gameObject.SetActive(false);
        return particles;
    }

    private static void ValidateMotion(Animator animator, params AnimationClip[] clips)
    {
        if (!animator.isHuman || !animator.avatar.isValid)
            throw new InvalidOperationException("Chef doesn't have a valid Humanoid Avatar.");
        foreach (var clip in clips)
        {
            if (!clip.isHumanMotion) throw new InvalidOperationException(clip.name + " is not a Humanoid motion.");
            var graph = PlayableGraph.Create();
            try
            {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Humanoid sample", animator);
                var playable = AnimationClipPlayable.Create(graph, clip);
                output.SetSourcePlayable(playable);
                graph.Play();
                playable.SetTime(0.05f);
                graph.Evaluate(0f);
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var index = animator.GetBoneTransform(HumanBodyBones.RightIndexDistal);
                var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Vector3 firstHand = hand.position, firstFoot = foot.position;
                Quaternion firstIndex = index.localRotation;
                playable.SetTime(clip.length * 0.47);
                graph.Evaluate(0f);
                File.AppendAllText(Report, $"{clip.name} humanoid={clip.isHumanMotion} seconds={clip.length:F2} handMovement={Vector3.Distance(firstHand, hand.position):F3} indexAngle={Quaternion.Angle(firstIndex, index.localRotation):F1} footMovement={Vector3.Distance(firstFoot, foot.position):F3}\n");
            }
            finally { graph.Destroy(); }
        }
    }

    private static T Asset<T>(string name, Func<T> create) where T : Object
    {
        string path = Folder + "/" + name;
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
            return existing;
        T value = create();
        AssetDatabase.CreateAsset(value, path);
        return value;
    }

    private static Sprite Shadow()
    {
        string path = Folder + "/Foot Shadow.png";
        if (AssetDatabase.LoadAssetAtPath<Sprite>(path) == null)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var pixels = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float radius = new Vector2(x + 0.5f - 32f, y + 0.5f - 32f).magnitude / 31f;
                pixels[y * 64 + x] = new Color(1, 1, 1, 1f - Mathf.SmoothStep(0.05f, 1f, radius));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 64;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Bounds BoundsOf(IEnumerable<Renderer> renderers)
    {
        var bounds = renderers.Select(r => r is SpriteRenderer sr ? CakeToolScreenBounds.VisibleBounds(sr) : r.bounds).ToArray();
        return bounds.Skip(1).Aggregate(bounds[0], (current, next) => { current.Encapsulate(next); return current; });
    }

    private static Transform Part(Transform parent, string name, Vector3 local)
    {
        var part = new GameObject(name).transform;
        part.SetParent(parent, false);
        part.localPosition = local;
        return part;
    }

    private static void Assign(SerializedObject data, string field, Object obj) => data.FindProperty(field).objectReferenceValue = obj;

    private sealed class PoseAuthor : IDisposable
    {
        private readonly Animator animator;
        private readonly HumanPoseHandler handler;
        private readonly Transform[] bones;
        private readonly Quaternion[] rotation;
        private readonly Vector3[] positions;
        private readonly Transform pelvis, spine, chest, head;
        private readonly Limb leftLeg, rightLeg, leftArm, rightArm;
        private readonly float modelScale;
        private HumanPose pose;

        private sealed class Limb
        {
            public Transform root, joint, end;
            public Vector3 neutral;
            public Quaternion endRotation, palm;
        }

        public PoseAuthor(Animator animator)
        {
            this.animator = animator;
            modelScale = animator.transform.lossyScale.x;
            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            bones = animator.GetComponentsInChildren<Transform>(true);
            rotation = bones.Select(x => x.localRotation).ToArray();
            positions = bones.Select(x => x.localPosition).ToArray();
            pelvis = bones.Single(x => x.name == "Bip01");
            spine = Bone(HumanBodyBones.Spine);
            chest = Bone(HumanBodyBones.Chest);
            head = Bone(HumanBodyBones.Head);
            leftLeg = Find(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            rightLeg = Find(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            leftArm = Find(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            rightArm = Find(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            leftArm.palm = Palm(leftArm.end, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftLittleProximal, false);
            rightArm.palm = Palm(rightArm.end, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightThumbProximal, HumanBodyBones.RightLittleProximal, true);
        }

        public AnimationClip Bake(string name, float duration, bool loop)
        {
            var clip = new AnimationClip { name = name, frameRate = 30 };
            int frames = Mathf.CeilToInt(duration * 30);
            var muscles = Enumerable.Range(0, HumanTrait.MuscleCount + 7).Select(i => new Keyframe[frames + 1]).ToArray();
            for (int frame = 0; frame <= frames; frame++)
            {
                float t = (float)frame / frames;
                Sample(name, t);
                for (int j = 0; j < pose.muscles.Length; j++)
                    muscles[j][frame] = new Keyframe(t * duration, pose.muscles[j]);
                int offset = pose.muscles.Length;
                for (int j = 0; j < 3; j++)
                    muscles[offset + j][frame] = new Keyframe(t * duration, pose.bodyPosition[j]);
                for (int j = 0; j < 4; j++)
                {
                    float sign = pose.bodyRotation.w < 0f ? -1f : 1f;
                    muscles[offset + 3 + j][frame] = new Keyframe(t * duration, pose.bodyRotation[j] * sign);
                }
            }

            var properties = HumanTrait.MuscleName.Select(MuscleProperty)
                .Concat(new[] { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" }).ToArray();
            var bindings = properties.Select(x => EditorCurveBinding.FloatCurve("", typeof(Animator), x)).ToArray();
            var curves = muscles.Select(keys =>
            {
                if (keys.All(key => Mathf.Abs(key.value - keys[0].value) < 0.00008f))
                    return AnimationCurve.Constant(0f, duration, keys[0].value);
                var curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++)
                    curve.SmoothTangents(i, 0f);
                return curve;
            }).ToArray();
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            clip.EnsureQuaternionContinuity();

            string path = Folder + "/" + name + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null) AssetDatabase.CreateAsset(clip, path);
            else { EditorUtility.CopySerialized(clip, existing); Object.DestroyImmediate(clip); clip = existing; }
            return clip;
        }

        public void SetPose(string name, float t)
        {
            Sample(name, t);
            // Keep the scene-authored body origin. SetHumanPose expects world-space position for the body.
            Vector3 anchor = animator.transform.position;
            Quaternion heading = animator.transform.rotation;
            pose.bodyPosition = (anchor + heading * (pose.bodyPosition * modelScale)) / animator.humanScale;
            pose.bodyRotation = heading * pose.bodyRotation;
            handler.SetHumanPose(ref pose);
        }

        private void Sample(string name, float t)
        {
            for (int i = 1; i < bones.Length; i++)
                bones[i].SetLocalPositionAndRotation(positions[i], rotation[i]);

            bool walking = name == "Walk";
            bool beckoning = name == "Beckon";
            float cycle = t * Mathf.PI * 2f;
            float walkSway = Mathf.Sin(cycle);
            float breath = Mathf.Sin(cycle);
            float gesture = beckoning ? Ramp(0.06f, 0.31f, t) * (1f - Ramp(0.76f, 0.98f, t)) : 0f;
            float curl = beckoning ? Mathf.Max(Pulse(0.31f, 0.49f, t), Pulse(0.51f, 0.72f, t)) : 0f;
            float shift = walking ? walkSway * 0.021f : -0.014f - 0.017f * gesture;
            float lift = walking ? -0.033f + 0.018f * (0.5f - 0.5f * Mathf.Cos(cycle * 2f)) : -0.024f + breath * 0.005f;
            pelvis.position += animator.transform.TransformVector(new Vector3(shift, lift, 0f));

            if (walking)
            {
                Step(leftLeg, t + 0.19f);
                Step(rightLeg, t + 0.69f);
            }
            else
            {
                PutFoot(leftLeg, leftLeg.neutral + new Vector3(-0.006f, 0f, 0.02f), 0f);
                PutFoot(rightLeg, rightLeg.neutral + new Vector3(0.005f, 0f, -0.018f), 0f);
            }

            Rotate(spine, walking ? 3f : 1.5f * gesture, walking ? walkSway * 2.4f : -3.5f * gesture, walking ? walkSway * 2f : 1.1f);
            Rotate(chest, walking ? 0f : 2f * gesture, walking ? -walkSway * 5f : -5f * gesture, walking ? -walkSway : 0f);
            Rotate(head, walking ? 1.5f + Mathf.Sin(cycle * 2f) * 1.3f : 2f * breath + 7f * Pulse(0.34f, 0.68f, t) * gesture,
                walking ? -walkSway * 2f : -2f * breath + 5f * gesture, walking ? -walkSway : -3f * gesture);

            PutHand(leftArm, new Vector3(-0.22f, 1.025f + (walking ? lift * 0.18f : breath * 0.004f), 0.27f),
                new Vector3(-0.85f, -1f, -0.35f), new Vector3(0.15f, 0f, 1f), Vector3.up);
            Vector3 right = new Vector3(0.205f, 0.92f + (walking ? Mathf.Abs(walkSway) * 0.018f : breath * 0.007f),
                0.025f + (walking ? -walkSway * 0.078f : 0.035f));
            Vector3 inviting = new Vector3(0.36f + 0.02f * curl, 1.24f + 0.045f * curl, 0.33f - 0.11f * curl);
            PutHand(rightArm, Vector3.Lerp(right, inviting, gesture), new Vector3(0.85f, -1f, -0.34f),
                Vector3.Slerp(new Vector3(0.05f, -1f, 0.09f), new Vector3(0.30f, 0.43f + curl * 0.9f, 0.9f), gesture),
                Vector3.Slerp(Vector3.left, new Vector3(-0.37f, 0.91f, 0.05f), gesture));

            handler.GetHumanPose(ref pose);
            pose.bodyPosition = animator.transform.InverseTransformPoint(pose.bodyPosition * animator.humanScale);
            pose.bodyRotation = Quaternion.Inverse(animator.transform.rotation) * pose.bodyRotation;
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                string muscle = HumanTrait.MuscleName[i];
                if (muscle.StartsWith("Right ") && muscle.Contains(" Stretched") && !muscle.Contains("Thumb"))
                    pose.muscles[i] = Mathf.Lerp(0.31f, Mathf.Lerp(0.86f, -0.58f, curl), gesture);
                else if (muscle.StartsWith("Left ") && muscle.Contains(" Stretched") && !muscle.Contains("Thumb"))
                    pose.muscles[i] = 0.57f;
            }
        }

        private void Step(Limb leg, float phase)
        {
            phase = Mathf.Repeat(phase, 1f);
            const float stance = 0.62f;
            const float stride = 0.61f;
            float swing = Mathf.Clamp01((phase - stance) / (1f - stance));
            float z = stride * (stance * 0.5f - Mathf.Min(phase, stance) + stance * Mathf.SmoothStep(0f, 1f, swing));
            float clearance = 0.08f * Mathf.Pow(Mathf.Sin(swing * Mathf.PI), 1.35f);
            float roll = 14f * Pulse(0.50f, 0.72f, phase) - 9f * Pulse(0.76f, 1f, phase);
            PutFoot(leg, leg.neutral + new Vector3(0f, clearance, z), roll);
        }

        private void PutFoot(Limb leg, Vector3 local, float roll)
        {
            Reach(leg, local, Vector3.forward);
            leg.end.rotation = animator.transform.rotation * Quaternion.AngleAxis(roll, Vector3.right) * leg.endRotation;
        }

        private void PutHand(Limb arm, Vector3 local, Vector3 bend, Vector3 fingers, Vector3 palm)
        {
            Reach(arm, local, bend);
            arm.end.rotation = animator.transform.rotation * Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(arm.palm);
        }

        private void Reach(Limb limb, Vector3 local, Vector3 localBend)
        {
            Vector3 root = limb.root.position;
            float a = Vector3.Distance(root, limb.joint.position);
            float b = Vector3.Distance(limb.joint.position, limb.end.position);
            Vector3 delta = animator.transform.TransformPoint(local) - root;
            Vector3 axis = delta.normalized;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + 0.0001f, a + b - 0.0001f);
            Vector3 bend = Vector3.ProjectOnPlane(animator.transform.TransformDirection(localBend), axis).normalized;
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            Vector3 joint = root + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            limb.root.rotation = Quaternion.FromToRotation(limb.joint.position - root, joint - root) * limb.root.rotation;
            limb.joint.rotation = Quaternion.FromToRotation(limb.end.position - limb.joint.position, root + axis * distance - limb.joint.position) * limb.joint.rotation;
        }

        private void Rotate(Transform bone, float x, float y, float z)
        {
            Quaternion axes = animator.transform.rotation;
            bone.rotation = axes * Quaternion.Euler(x, y, z) * Quaternion.Inverse(axes) * bone.rotation;
        }

        private Limb Find(HumanBodyBones start, HumanBodyBones mid, HumanBodyBones end)
        {
            Transform tip = Bone(end);
            return new Limb
            {
                root = Bone(start), joint = Bone(mid), end = tip,
                neutral = animator.transform.InverseTransformPoint(tip.position),
                endRotation = Quaternion.Inverse(animator.transform.rotation) * tip.rotation
            };
        }

        private Quaternion Palm(Transform hand, HumanBodyBones middle, HumanBodyBones thumb, HumanBodyBones little, bool right)
        {
            Vector3 forward = hand.InverseTransformDirection(Bone(middle).position - hand.position);
            Vector3 normal = hand.InverseTransformDirection(Vector3.Cross(Bone(thumb).position - hand.position, Bone(little).position - hand.position));
            return Quaternion.LookRotation(forward, right ? -normal : normal);
        }

        private Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);

        private static string MuscleProperty(string muscle)
        {
            string[] words = muscle.Split(' ');
            if (words.Length < 3 || !new[] { "Thumb", "Index", "Middle", "Ring", "Little" }.Contains(words[1]))
                return muscle;
            return words[0] + "Hand." + words[1] + "." + string.Join(" ", words.Skip(2));
        }

        private static float Ramp(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
        private static float Pulse(float from, float to, float t) => Mathf.Sin(Mathf.PI * Mathf.InverseLerp(from, to, t));
        public void Dispose() => handler.Dispose();
    }
}

