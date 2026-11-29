using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class JuiceFinalPresentation : ServingFinalPresentation
{
    [SerializeField, Min(0f)] private float glassExitDelay = 0.12f;
    [SerializeField, Min(0.1f)] private float glassExitDuration = 1.2f;
    [SerializeField, Min(0f)] private float glassExitOvershoot = 0.25f;

    private SlideOutObject glassExit;
    private bool glassExited;
    private Transform animatedGlass;
    private Vector3 glassHome, glassScale;
    private Sequence glassPop;

    public IEnumerator PrepareAndPresentDrink(Transform glass, SpriteRenderer glassFront, Vector3 strawTip, SlideOutObject exit)
    {
        animatedGlass = glass;
        glassHome = glass.localPosition;
        glassScale = glass.localScale;
        if (glassExitDelay > 0f)
            yield return new WaitForSeconds(glassExitDelay);

        Vector3 lift = glass.parent.InverseTransformVector(Vector3.up * (glassFront.bounds.size.y * 0.12f));
        glassPop = DOTween.Sequence()
            .Append(glass.DOLocalMove(glassHome + lift, 0.22f).SetEase(Ease.OutCubic))
            .Join(glass.DOScale(glassScale * 1.08f, 0.22f).SetEase(Ease.OutCubic))
            .Append(glass.DOLocalMove(glassHome + lift * 0.65f, 0.16f).SetEase(Ease.InOutSine))
            .Join(glass.DOScale(glassScale * 1.03f, 0.16f).SetEase(Ease.InOutSine));
        yield return glassPop.WaitForCompletion();
        glassPop = null;

        if (exit != null)
        {
            glassExit = exit;
            glassExited = false;
            exit.direction = SlideOutObject.ExitDirection.Right;
            exit.duration = glassExitDuration;
            exit.extraDistance = glassExitOvershoot;
            exit.Completed += OnGlassExited;
            exit.enabled = true;
            while (!glassExited)
                yield return null;
            ClearGlassExit();
        }

        glass.gameObject.SetActive(false);
        yield return PhotographDrink(glass, glassFront, strawTip);
    }

    private IEnumerator PhotographDrink(Transform source, SpriteRenderer front, Vector3 strawTip)
    {
        Camera camera = Camera.main;
        Transform stage = CreateStage("Juice photo studio");
        stage.SetParent(transform, true);
        int layer = front.sortingLayerID;
        float height = ViewportPoint(camera, 0.5f, 1f).y - ViewportPoint(camera, 0.5f, 0f).y;
        float width = height * camera.aspect;
        SpriteRenderer backdrop = BuildServingBackdrop(stage, camera, layer, 110);
        Sprite disc = CreateSoftDisc();

        Transform glass = CreatePart(stage, "Player decorated juice glass");
        Transform artwork = CopyDrinkArtwork(source, front, glass, layer, out SpriteRenderer cup);
        Bounds cupBounds = CakeToolScreenBounds.VisibleBounds(cup);
        artwork.position -= new Vector3(cupBounds.center.x, cupBounds.min.y, 0f);
        Bounds drink = CombinedBounds(glass);
        Vector3 tip = artwork.TransformPoint(strawTip);
        Vector3 grip = new Vector3(-cupBounds.extents.x * 0.78f, cupBounds.extents.y * 1.06f, 0f);
        const float tilt = 24f;
        Quaternion sippingAngle = Quaternion.Euler(0f, 0f, tilt);

        Transform mascot = CreatePart(stage, "Juice bar mascot");
        Vector3 floor = ViewportPoint(camera, 0.5f, 0.080f);
        float mascotHeight = Mathf.Min(height * 0.91f, width * 0.93f);
        mascot.localScale = Vector3.one * (mascotHeight / 2f);
        mascot.position = floor;
        var rig = new JuiceMascotRig(mascot, LoadMascotParts(), CreateArmArtwork(),
            CreateHandArtwork(false), CreateHandArtwork(true), layer);
        rig.Pose(1f, 0f, 0f, floor);
        Vector3 mouthOffset = rig.MouthPosition - floor;

        Vector3 glassHome = ViewportPoint(camera, 0.62f, 0.355f);
        float reachScale = (floor.y + mouthOffset.y - glassHome.y) / Mathf.Max(0.01f, (sippingAngle * tip).y);
        float limitScale = Mathf.Min(height * 0.47f / drink.size.y, width * 0.31f / drink.size.x);
        glass.localScale = Vector3.one * Mathf.Clamp(reachScale, limitScale * 0.70f, limitScale);
        Vector3 tiltedTip = sippingAngle * (tip * glass.localScale.x);
        float sipLift = floor.y + mouthOffset.y - glassHome.y - tiltedTip.y;
        Vector3 tastePosition = glassHome + new Vector3(-height * 0.027f, sipLift, 0f);
        Vector3 mascotAtSip = floor;
        mascotAtSip.x = tastePosition.x + tiltedTip.x - mouthOffset.x;
        Vector3 mascotHome = mascotAtSip - Vector3.right * (height * 0.030f);
        Vector3 mascotStart = ViewportPoint(camera, -0.16f, 0.080f);
        mascot.position = mascotStart;

        SpriteRenderer footShadow = AddSprite(CreatePart(stage, "Mascot foot shadow"), disc, layer, 113);
        footShadow.transform.position = mascotStart;
        footShadow.transform.localScale = new Vector3(mascotHeight * 0.39f, mascotHeight * 0.06f, 1f);
        footShadow.color = new Color(0.25f, 0.13f, 0.19f, 0.43f);

        SpriteRenderer counter = AddSprite(CreatePart(stage, "Juice serving counter"), CreateServingCounter(), layer, 115);
        float counterWidth = Mathf.Max(cupBounds.size.x * glass.localScale.x * 1.48f, height * 0.32f);
        counter.transform.position = glassHome + Vector3.right * (counterWidth * 0.18f);
        counter.transform.localScale = new Vector3(counterWidth, height * 0.31f * 320f / 256f, 1f);
        counter.color = new Color(1f, 1f, 1f, 0f);
        SpriteRenderer glassShadow = AddSprite(CreatePart(stage, "Glass contact shadow"), disc, layer, 116);
        glassShadow.transform.position = glassHome + Vector3.up * (height * 0.003f);
        glassShadow.transform.localScale = new Vector3(cupBounds.size.x * glass.localScale.x * 1.19f, height * 0.025f, 1f);
        glassShadow.color = new Color(0.30f, 0.18f, 0.17f, 0f);

        SpriteRenderer flash = AddSprite(CreatePart(stage, "Shutter flash"), disc, layer, 147);
        flash.transform.position = (mascotHome + glassHome) * 0.5f + Vector3.up * (height * 0.36f);
        flash.transform.localScale = new Vector3(width * 1.75f, height * 2.3f, 1f);
        flash.color = new Color(1f, 0.98f, 0.92f, 0f);

        void TastePose(float sip, float reaction, float nod)
        {
            glass.position = Vector3.Lerp(glassHome, tastePosition, sip);
            glass.rotation = Quaternion.Euler(0f, 0f, tilt * sip);
            mascot.position = Vector3.Lerp(mascotHome, mascotAtSip, sip);
            footShadow.transform.position = mascot.position;
            glassShadow.color = new Color(0.30f, 0.18f, 0.17f, Mathf.Lerp(0.64f, 0.27f, sip));
            rig.Pose(sip, reaction, nod, glass.TransformPoint(grip));
        }

        rig.Pose(0f, 0f, 0f, glassHome);
        glass.gameObject.SetActive(false);
        glass.position = glassHome;
        Timeline = DOTween.Sequence().SetLink(stage.gameObject);
        Timeline.Append(backdrop.DOFade(1f, 0.28f));
        Timeline.Append(DOTween.To(() => 0f, progress =>
        {
            mascot.position = Vector3.Lerp(mascotStart, mascotHome, progress);
            footShadow.transform.position = mascot.position;
            float walk = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 1f, progress));
            rig.Walk(progress * 4.5f, walk);
        }, 1f, 1.85f).SetEase(Ease.OutSine));
        Timeline.Insert(0.42f, counter.DOFade(1f, 0.42f));
        Timeline.InsertCallback(0.84f, () => glass.gameObject.SetActive(true));
        foreach (SpriteRenderer part in glass.GetComponentsInChildren<SpriteRenderer>(true))
        {
            float alpha = part.color.a;
            part.color = new Color(part.color.r, part.color.g, part.color.b, 0f);
            Timeline.Insert(0.84f, part.DOFade(alpha, 0.30f));
        }
        Timeline.Insert(0.84f, glassShadow.DOFade(0.64f, 0.30f));
        Timeline.AppendInterval(0.16f);
        Timeline.Append(DOTween.To(() => 0f, value => TastePose(value, 0f, 0f), 1f, 0.58f).SetEase(Ease.InOutSine));
        Timeline.AppendInterval(0.48f);
        Timeline.Append(DOTween.To(() => 1f, value => TastePose(value, 0f, 0f), 0f, 0.44f).SetEase(Ease.InOutSine));
        Timeline.Append(DOTween.To(() => 0f, value => TastePose(0f, value, Mathf.Sin(value * Mathf.PI)), 1f, 0.42f)
            .SetEase(Ease.OutCubic));
        Timeline.AppendInterval(0.40f);
        yield return Timeline.WaitForCompletion();
        Timeline = null;

        Bounds subject = CombinedBounds(mascot);
        subject.Encapsulate(CombinedBounds(glass));
        yield return CaptureCompletion(camera, subject, new Vector2(0.13f, 0.08f), Shutter);

        IEnumerator Shutter()
        {
            PlayCelebration();
            flash.color = new Color(1f, 0.98f, 0.92f, 0.85f);
            Timeline = DOTween.Sequence().SetLink(stage.gameObject).Append(flash.DOFade(0f, 0.25f))
                .AppendInterval(0.11f);
            yield return Timeline.WaitForCompletion();
            Timeline = null;
        }
    }

    private Transform CopyDrinkArtwork(Transform source, SpriteRenderer front, Transform glass, int layer, out SpriteRenderer cup)
    {
        Transform copy = CreatePart(glass, "Decorated glass artwork");
        var group = glass.gameObject.AddComponent<SortingGroup>();
        group.sortingLayerID = layer;
        group.sortingOrder = 140;
        cup = null;
        Material material = CreateSpriteMaterial();
        var block = new MaterialPropertyBlock();
        foreach (SpriteRenderer original in source.GetComponentsInChildren<SpriteRenderer>(true))
        {
            bool visible = original.enabled;
            for (Transform node = original.transform; node != source && node != null; node = node.parent)
                visible &= node.gameObject.activeSelf;
            if (!visible || original.sprite == null || original.name == "base shadow") continue;
            Transform part = CreatePart(copy, original.name);
            part.localPosition = source.InverseTransformPoint(original.transform.position);
            part.localRotation = Quaternion.Inverse(source.rotation) * original.transform.rotation;
            Vector3 renderedScale = original.transform.lossyScale;
            Vector3 rootScale = source.lossyScale;
            part.localScale = new Vector3(renderedScale.x / rootScale.x, renderedScale.y / rootScale.y, renderedScale.z / rootScale.z);
            SpriteRenderer art = AddSprite(part, original.sprite, layer, original.sortingOrder);
            if (original == front) cup = art;
            art.color = original.color;
            art.flipX = original.flipX;
            art.flipY = original.flipY;
            art.sharedMaterial = material;
            original.GetPropertyBlock(block);
            art.SetPropertyBlock(block);
        }
        return copy;
    }

    private Sprite[] LoadMascotParts()
    {
        Texture2D atlas = Resources.Load<Texture2D>("JuiceBarMascot");
        // Authored rectangles use the source image's top-left origin.
        var crops = new[] { new Rect(44, 53, 556, 510), new Rect(744, 86, 368, 503),
            new Rect(121, 652, 193, 583), new Rect(314, 652, 194, 583), new Rect(702, 787, 506, 307) };
        var parts = new Sprite[crops.Length];
        for (int i = 0; i < crops.Length; i++)
        {
            Rect crop = crops[i];
            Rect rect = new Rect(crop.x, atlas.height - crop.yMax, crop.width, crop.height);
            Vector2 pivot = i == 4 ? new Vector2(0.05f, 0.20f) : Vector2.one * 0.5f;
            parts[i] = Own(Sprite.Create(atlas, rect, pivot, 400f, 0, SpriteMeshType.FullRect));
        }
        return parts;
    }

    private Sprite CreateArmArtwork() => CreateGraphic(96, 44, Vector2.one * 0.5f, uv =>
    {
        Vector2 center = new Vector2(Mathf.Clamp(uv.x, 0.23f, 0.77f), 0.5f);
        float distance = Vector2.Scale(uv - center, new Vector2(96f / 44f, 1f)).magnitude;
        float alpha = SoftEdge(distance, 0.43f, 0.47f);
        Color skin = Color.Lerp(new Color(0.61f, 0.28f, 0.17f), new Color(0.90f, 0.52f, 0.29f), uv.y);
        Color result = Color.Lerp(new Color(0.36f, 0.15f, 0.12f), skin, SoftEdge(distance, 0.37f, 0.42f));
        result.a = alpha;
        return result;
    });

    private Sprite CreateServingCounter() => CreateGraphic(320, 256, new Vector2(0.5f, 0.865f), uv =>
    {
        Color color = Color.clear;
        if (RoundedBox(uv, new Rect(0.055f, 0.045f, 0.89f, 0.115f), 0.046f))
            color = new Color(0.22f, 0.13f, 0.15f, 0.31f);
        if (RoundedBox(uv, new Rect(0.09f, 0.082f, 0.82f, 0.72f), 0.033f))
            color = Color.Lerp(new Color(0.17f, 0.38f, 0.39f), new Color(0.39f, 0.65f, 0.61f), uv.y);
        if (RoundedBox(uv, new Rect(0.17f, 0.17f, 0.66f, 0.52f), 0.052f))
            color = new Color(0.19f, 0.43f, 0.43f);
        if (RoundedBox(uv, new Rect(0.187f, 0.188f, 0.626f, 0.48f), 0.042f))
            color = Color.Lerp(new Color(0.29f, 0.53f, 0.51f), new Color(0.46f, 0.68f, 0.62f), uv.y);
        if (RoundedBox(uv, new Rect(0.40f, 0.548f, 0.20f, 0.041f), 0.020f))
            color = new Color(0.88f, 0.64f, 0.32f);
        if (RoundedBox(uv, new Rect(0.024f, 0.722f, 0.952f, 0.127f), 0.032f))
            color = Color.Lerp(new Color(0.65f, 0.40f, 0.23f), new Color(0.91f, 0.69f, 0.44f), Mathf.InverseLerp(0.72f, 0.85f, uv.y));
        float edge = Mathf.Lerp(0.022f, 0.116f, Mathf.InverseLerp(0.80f, 0.96f, uv.y));
        if (uv.y >= 0.80f && uv.y <= 0.96f && uv.x >= edge && uv.x <= 1f - edge)
        {
            float grain = 0.02f * Mathf.Sin(uv.x * 8f + uv.y * 182f);
            color = Color.Lerp(new Color(0.97f, 0.81f, 0.56f), new Color(1f, 0.91f, 0.72f), (uv.y - 0.80f) / 0.16f + grain);
        }
        return color;
    });

    private Sprite CreateHandArtwork(bool approval) => CreateGraphic(96, 96,
        approval ? new Vector2(0.42f, 0.18f) : new Vector2(0.14f, 0.33f), uv =>
    {
        Vector2 wrist = approval ? new Vector2(0.42f, 0.16f) : new Vector2(0.08f, 0.33f);
        float distance = Capsule(uv, wrist, new Vector2(0.55f, 0.42f), 0.15f);
        distance = Mathf.Min(distance, Capsule(uv, new Vector2(0.48f, 0.42f), new Vector2(0.77f, 0.46f), 0.175f));
        Vector2 thumbEnd = approval ? new Vector2(0.45f, 0.86f) : new Vector2(0.81f, 0.57f);
        distance = Mathf.Min(distance, Capsule(uv, new Vector2(0.47f, 0.45f), thumbEnd, 0.116f));
        Color skin = Color.Lerp(new Color(0.71f, 0.33f, 0.19f), new Color(0.94f, 0.54f, 0.29f), uv.y);
        Color ink = new Color(0.38f, 0.16f, 0.12f);
        Color color = Color.Lerp(ink, skin, SoftEdge(distance, -0.043f, -0.020f));
        float seam = SoftEdge(Mathf.Abs(uv.y - 0.43f + (uv.x - 0.74f) * 0.18f), 0.006f, 0.019f);
        color = Color.Lerp(color, ink, seam * Mathf.SmoothStep(0f, 0.50f, Mathf.InverseLerp(0.61f, 0.82f, uv.x)));
        color.a = SoftEdge(distance, -0.010f, 0.009f);
        return color;
    });

    private static float Capsule(Vector2 point, Vector2 a, Vector2 b, float radius)
    {
        Vector2 axis = b - a;
        float along = Mathf.Clamp01(Vector2.Dot(point - a, axis) / axis.sqrMagnitude);
        return (point - a - axis * along).magnitude - radius;
    }
    private static float SoftEdge(float distance, float inner, float outer) =>
        1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, distance));

    private static bool RoundedBox(Vector2 point, Rect rectangle, float radius)
    {
        Vector2 closest = new Vector2(Mathf.Clamp(point.x, rectangle.xMin + radius, rectangle.xMax - radius),
            Mathf.Clamp(point.y, rectangle.yMin + radius, rectangle.yMax - radius));
        return (point - closest).sqrMagnitude <= radius * radius;
    }

    private void OnGlassExited() => glassExited = true;

    private void ClearGlassExit()
    {
        if (glassExit == null)
            return;

        glassExit.Completed -= OnGlassExited;
        glassExit.enabled = false;
        glassExit = null;
    }

    public void ResetDrinkPresentation()
    {
        ClearGlassExit();
        glassPop?.Kill();
        glassPop = null;
        if (animatedGlass != null)
        {
            animatedGlass.localPosition = glassHome;
            animatedGlass.localScale = glassScale;
        }
        animatedGlass = null;
        ResetPresentation();
    }

    protected override void OnDestroy()
    {
        ClearGlassExit();
        glassPop?.Kill();
        base.OnDestroy();
    }
}
