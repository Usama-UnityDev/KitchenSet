using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;

public class CakeFinalPresentation : ServingFinalPresentation
{
    private const int BaseLayer = 0;
    private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Beckon = Animator.StringToHash("Base Layer.Beckon");
    private static readonly int WalkSpeed = Animator.StringToHash("Walk Speed");
    private static readonly int IdleSpeed = Animator.StringToHash("Idle Speed");
    private static readonly int BeckonSpeed = Animator.StringToHash("Beckon Speed");
    private static readonly int Arrived = Animator.StringToHash("Arrived");
    private static readonly int Invite = Animator.StringToHash("Invite");

    [Serializable]
    private sealed class CakeLayer
    {
        public SpriteRenderer source;
        public SpriteRenderer display;
        public bool copySelectedSprite;
    }

    [Header("Recipe 5 Scene")]
    [SerializeField] private Camera presentationCamera;
    [SerializeField] private CanvasGroup background;
    [SerializeField] private Animator chefAnimator;
    [SerializeField] private Transform chefTravel;
    [SerializeField] private Transform chefFacing;
    [SerializeField] private Transform trayPresentation;
    [SerializeField] private Transform entrance;
    [SerializeField] private Transform standingSpot;
    [SerializeField] private Renderer servingPlate;
    [SerializeField] private SpriteRenderer[] photoCakeLayers;
    [SerializeField] private CakeLayer[] playerCakeLayers;

    [Header("Chef Timing")]
    [SerializeField, Min(0.05f)] private float walkSpeed = 1f;
    [SerializeField, Min(0.05f)] private float idleSpeed = 1f;
    [SerializeField, Min(0.05f)] private float beckonSpeed = 1f;
    [SerializeField, Min(0.1f), Tooltip("Walk cycles between the Entrance and Standing Spot. Enable Loop Time on repeating Walk replacement clips.")]
    private float walkCycles = 3.5f;
    [SerializeField, Min(0f)] private float idleBeforeBeckon = 0.6f;
    [SerializeField, Min(0f)] private float photoDelay = 0.25f;
    [SerializeField, Min(0f)] private float backgroundFade = 0.3f;
    [SerializeField] private AnimationCurve walkTravel = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [SerializeField] private AnimationCurve faceAudience = AnimationCurve.EaseInOut(0.73f, 0f, 1f, 1f);
    [SerializeField, Tooltip("Adjust the entrance to stay offscreen on wider displays.")]
    private bool keepEntranceOffscreen = true;
    [SerializeField, Min(0f)] private float entranceClearance = 3.4f;

    [Header("Completion Photo")]
    [SerializeField, Min(0f)] private float photoHeightBelowHead = 10f;
    [SerializeField] private Vector2 photoPadding = new Vector2(0.06f, 0.08f);

    [Header("Recipe 4 Exit")]
    [SerializeField] private ParticleSystem toppingShower;
    [SerializeField] private Sprite[] sprinkleSprites = Array.Empty<Sprite>();
    [SerializeField, Min(0f)] private float showerDuration = 1.5f;
    [SerializeField, Min(0f)] private float showerSettleTime = 1.6f;
    [SerializeField, Min(0.01f)] private float cakePopScale = 1.12f;
    [SerializeField, Min(0f)] private float cakePopUpTime = 0.22f;
    [SerializeField, Min(0f)] private float cakePopDownTime = 0.26f;

    public IEnumerator PrepareAndPresent(Transform cakeRoot, Transform cakeItems, SlideOutObject exit)
    {
        yield return SprinkleShower();

        Vector3 size = cakeRoot.localScale;
        yield return cakeRoot.DOScale(size * cakePopScale, cakePopUpTime).SetEase(Ease.OutSine).WaitForCompletion();
        yield return cakeRoot.DOScale(size, cakePopDownTime).SetEase(Ease.OutBack).WaitForCompletion();
        if (exit != null && exit.gameObject.activeInHierarchy)
            yield return PlayCakeExit(exit);

        BuildPlatedCake(cakeItems);
        if (SequentialAnimatorController.Instance != null)
            SequentialAnimatorController.Instance.StartSequence(gameObject);
        else
            gameObject.SetActive(true);
    }

    private static IEnumerator PlayCakeExit(SlideOutObject exit)
    {
        bool finished = false;
        void OnCompleted() => finished = true;

        exit.Completed += OnCompleted;
        try
        {
            exit.enabled = true;
            while (!finished && exit.isActiveAndEnabled)
                yield return null;
        }
        finally
        {
            exit.Completed -= OnCompleted;
        }
    }

    private IEnumerator SprinkleShower()
    {
        if (toppingShower == null || showerDuration <= 0f)
            yield break;

        toppingShower.gameObject.SetActive(true);
        toppingShower.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = toppingShower.main;
        main.duration = showerDuration;
        var sheet = toppingShower.textureSheetAnimation;
        if (sprinkleSprites.Length > 0)
        {
            Sprite sprite = sprinkleSprites[UnityEngine.Random.Range(0, sprinkleSprites.Length)];
            if (sprite != null)
            {
                if (sheet.spriteCount > 0)
                    sheet.SetSprite(0, sprite);
                else
                    sheet.AddSprite(sprite);
            }
        }
        toppingShower.Play();
        PlayCelebration();
        yield return new WaitForSeconds(showerDuration + showerSettleTime);
        toppingShower.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        toppingShower.gameObject.SetActive(false);
    }

    private void BuildPlatedCake(Transform cakeItems)
    {
        var properties = new MaterialPropertyBlock();
        foreach (CakeLayer layer in playerCakeLayers)
        {
            if (layer.source == null || layer.display == null)
                continue;

            // The decorating stage may already be inactive. Only read visibility inside the actual cake.
            bool visible = layer.source.enabled;
            for (Transform part = layer.source.transform; part != null; part = part.parent)
            {
                visible &= part.gameObject.activeSelf;
                if (part == cakeItems)
                    break;
            }

            if (layer.copySelectedSprite)
                layer.display.sprite = layer.source.sprite;
            layer.display.enabled = visible;
            layer.source.GetPropertyBlock(properties);
            layer.display.SetPropertyBlock(properties);
        }
    }

    private void OnEnable()
    {
        if (presentationCamera == null || background == null || chefAnimator == null || chefTravel == null ||
            chefFacing == null || entrance == null || standingSpot == null || chefAnimator.runtimeAnimatorController == null)
        {
            Debug.LogError("Assign the Recipe 5 scene references and Chef Animator controller.", this);
            return;
        }

        StartCoroutine(PresentCake());
    }

    private IEnumerator PresentCake()
    {
        Vector3 start = entrance.position;
        float cycles = walkCycles;
        Quaternion trayRotation = trayPresentation != null ? trayPresentation.rotation : Quaternion.identity;
        if (keepEntranceOffscreen)
        {
            float depth = presentationCamera.WorldToViewportPoint(start).z;
            float left = presentationCamera.ViewportToWorldPoint(new Vector3(0f, 0f, depth)).x;
            start.x = Mathf.Min(start.x, left - entranceClearance);
            float authoredDistance = Vector3.Distance(entrance.position, standingSpot.position);
            if (authoredDistance > 0.01f)
                cycles *= Vector3.Distance(start, standingSpot.position) / authoredDistance;
        }

        chefTravel.position = start;
        chefFacing.rotation = entrance.rotation;
        if (trayPresentation != null)
            trayPresentation.rotation = trayRotation;
        background.alpha = backgroundFade > 0f ? 0f : 1f;
        if (backgroundFade > 0f)
            Timeline = DOTween.Sequence().SetLink(gameObject).Append(background.DOFade(1f, backgroundFade));

        yield return null;
        chefAnimator.Rebind();
        if (!chefAnimator.isHuman || !chefAnimator.HasState(BaseLayer, Walk) ||
            !chefAnimator.HasState(BaseLayer, Idle) || !chefAnimator.HasState(BaseLayer, Beckon))
        {
            Debug.LogError("The Recipe 5 Chef Animator needs a Humanoid Avatar and Walk, Idle and Beckon states.", this);
            yield break;
        }

        chefAnimator.SetFloat(WalkSpeed, walkSpeed);
        chefAnimator.SetFloat(IdleSpeed, idleSpeed);
        chefAnimator.SetFloat(BeckonSpeed, beckonSpeed);
        chefAnimator.Play(Walk, BaseLayer, 0f);
        chefAnimator.Update(0f);

        float progress;
        do
        {
            progress = Mathf.Clamp01(chefAnimator.GetCurrentAnimatorStateInfo(BaseLayer).normalizedTime / cycles);
            chefTravel.position = Vector3.LerpUnclamped(start, standingSpot.position, walkTravel.Evaluate(progress));
            chefFacing.rotation = Quaternion.SlerpUnclamped(entrance.rotation, standingSpot.rotation, faceAudience.Evaluate(progress));
            if (trayPresentation != null)
                trayPresentation.rotation = trayRotation;
            if (progress < 1f)
                yield return null;
        }
        while (progress < 1f);

        chefTravel.position = standingSpot.position;
        chefFacing.rotation = standingSpot.rotation;
        if (trayPresentation != null)
            trayPresentation.rotation = trayRotation;
        chefAnimator.SetTrigger(Arrived);
        yield return WaitForState(Idle);
        yield return new WaitForSeconds(idleBeforeBeckon);
        chefAnimator.SetTrigger(Invite);
        yield return WaitForState(Beckon);
        PlayCelebration();
        yield return WaitForState(Idle);
        yield return new WaitForSeconds(photoDelay);
        yield return CaptureCompletion(presentationCamera, GetPhotoBounds(), photoPadding);
    }

    private IEnumerator WaitForState(int state)
    {
        while (chefAnimator.IsInTransition(BaseLayer) ||
               chefAnimator.GetCurrentAnimatorStateInfo(BaseLayer).fullPathHash != state)
            yield return null;
    }

    private Bounds GetPhotoBounds()
    {
        Bounds subject = CombinedBounds(chefAnimator.transform);
        float bottom = subject.max.y - photoHeightBelowHead;
        if (servingPlate != null)
        {
            subject.Encapsulate(servingPlate.bounds);
            bottom = Mathf.Min(bottom, servingPlate.bounds.min.y);
        }

        foreach (SpriteRenderer layer in photoCakeLayers)
            if (layer != null && layer.enabled && layer.gameObject.activeInHierarchy && layer.sprite != null)
                subject.Encapsulate(CakeToolScreenBounds.VisibleBounds(layer));

        Vector3 lower = subject.min;
        lower.y = Mathf.Max(lower.y, bottom);
        subject.SetMinMax(lower, subject.max);
        subject.Expand(new Vector3(Mathf.Max(0f, subject.size.y - subject.size.x), 0f, 0f));
        return subject;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ResetPresentation();
    }
}
