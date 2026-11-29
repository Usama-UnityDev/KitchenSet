using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Owns finale artwork, crops the completion photo and displays the scene's win card.</summary>
public abstract class ServingFinalPresentation : MonoBehaviour
{
    [SerializeField] private UnityEvent nextModeRequested = new UnityEvent();
    [SerializeField] private Shader presentationSpriteShader;
    [SerializeField] private string nextModeScene = "Home";
    [Header("Scene Win Panel")]
    [SerializeField] private GameObject winPanel;
    [SerializeField] private RectTransform winCard;
    [SerializeField] private RawImage winPhotograph;
    [SerializeField] private AspectRatioFitter winPhotoAspect;
    [SerializeField] private Button nextModeButton;

    private readonly List<Object> ownedAssets = new List<Object>();
    private Texture2D photograph;
    private bool navigating;

    public Texture2D Photograph => photograph;
    protected Transform Stage { get; private set; }
    protected Sequence Timeline { get; set; }

    protected void Awake()
    {
        if (winPanel != null) winPanel.SetActive(false);
    }

    protected Transform CreateStage(string stageName)
    {
        ResetPresentation();
        Stage = new GameObject(stageName).transform;
        return Stage;
    }

    protected T Own<T>(T asset) where T : Object
    {
        ownedAssets.Add(asset);
        return asset;
    }

    protected Material CreateSpriteMaterial() => Own(new Material(presentationSpriteShader));

    protected static Transform CreatePart(Transform parent, string partName)
    {
        Transform part = new GameObject(partName).transform;
        part.SetParent(parent, false);
        return part;
    }

    protected static SpriteRenderer AddSprite(Transform part, Sprite sprite, int layer, int order)
    {
        SpriteRenderer renderer = part.gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order;
        return renderer;
    }

    protected Sprite CreateGraphic(int width, int height, Vector2 pivot, System.Func<Vector2, Color> sample)
    {
        var texture = Own(new Texture2D(width, height, TextureFormat.RGBA32, false));
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            pixels[y * width + x] = sample(new Vector2((x + 0.5f) / width, (y + 0.5f) / height));
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Own(Sprite.Create(texture, new Rect(0f, 0f, width, height), pivot, width, 0, SpriteMeshType.FullRect));
    }

    protected Sprite CreateSoftDisc() => CreateGraphic(64, 64, Vector2.one * 0.5f, uv =>
    {
        float radius = (uv - Vector2.one * 0.5f).magnitude * 2f;
        return new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, radius));
    });

    protected SpriteRenderer BuildServingBackdrop(Transform stage, Camera camera, int layer, int order)
    {
        Sprite artwork = Resources.Load<Sprite>("ServingKitchen");
        SpriteRenderer backdrop = AddSprite(CreatePart(stage, "Serving kitchen and walkable floor"), artwork, layer, order);
        backdrop.sharedMaterial = CreateSpriteMaterial();
        Vector3 size = ViewportPoint(camera, 1f, 1f) - ViewportPoint(camera, 0f, 0f);
        backdrop.transform.position = ViewportPoint(camera, 0.5f, 0.5f);
        Vector3 artSize = artwork.bounds.size;
        float scale = Mathf.Max(size.x / artSize.x, size.y / artSize.y);
        backdrop.transform.localScale = Vector3.one * scale;
        backdrop.color = new Color(1f, 1f, 1f, 0f);
        return backdrop;
    }

    protected static Vector3 ViewportPoint(Camera camera, float x, float y)
    {
        return camera.ViewportToWorldPoint(new Vector3(x, y, camera.WorldToViewportPoint(Vector3.zero).z));
    }

    protected static Bounds CombinedBounds(Transform root)
    {
        Bounds result = new Bounds(root.position, Vector3.zero);
        bool first = true;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled) continue;
            Bounds visible = renderer is SpriteRenderer sprite ? CakeToolScreenBounds.VisibleBounds(sprite) : renderer.bounds;
            if (first) { result = visible; first = false; }
            else result.Encapsulate(visible);
        }
        return result;
    }

    protected static void PlayCelebration()
    {
        if (SoundManager.Instance != null)
            SoundManager.Instance.PlaySound(SoundManager.Instance.successSparkleSound);
    }

    protected IEnumerator CaptureCompletion(Camera camera, Bounds subject, Vector2 padding,
        System.Func<IEnumerator> afterCapture = null)
    {
        yield return new WaitForEndOfFrame();
        Vector3 min = camera.WorldToScreenPoint(subject.min);
        Vector3 max = camera.WorldToScreenPoint(subject.max);
        Rect viewport = camera.pixelRect;
        int left = Mathf.Clamp(Mathf.CeilToInt(viewport.xMin), 0, Screen.width - 1);
        int bottom = Mathf.Clamp(Mathf.CeilToInt(viewport.yMin), 0, Screen.height - 1);
        int right = Mathf.Clamp(Mathf.FloorToInt(viewport.xMax), left + 1, Screen.width);
        int top = Mathf.Clamp(Mathf.FloorToInt(viewport.yMax), bottom + 1, Screen.height);
        float padX = (max.x - min.x) * padding.x;
        float padY = (max.y - min.y) * padding.y;
        int x = Mathf.Clamp(Mathf.FloorToInt(min.x - padX), left, right - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(min.y - padY), bottom, top - 1);
        int width = Mathf.Clamp(Mathf.CeilToInt(max.x + padX) - x, 1, right - x);
        int height = Mathf.Clamp(Mathf.CeilToInt(max.y + padY) - y, 1, top - y);
        photograph = Own(new Texture2D(width, height, TextureFormat.RGB24, false));
        photograph.ReadPixels(new Rect(x, y, width, height), 0, 0);
        photograph.Apply();
        if (afterCapture != null) yield return afterCapture();
        ShowCompletion();
    }

    private void ShowCompletion()
    {
        if (winPanel == null || winCard == null || winPhotograph == null || winPhotoAspect == null || nextModeButton == null)
        {
            Debug.LogError("Assign the scene WIN PANEL references on the final presentation component.", this);
            return;
        }
        winPhotograph.texture = photograph;
        winPhotoAspect.aspectRatio = (float)photograph.width / photograph.height;
        nextModeButton.interactable = true;
        winPanel.transform.SetAsLastSibling();
        winPanel.SetActive(true);
        winCard.DOKill();
        winCard.localScale = Vector3.one * 0.82f;
        winCard.DOScale(1f, 0.4f).SetEase(Ease.OutBack);
    }

    public void NextMode()
    {
        if (navigating) return;
        navigating = true;
        if (nextModeRequested.GetPersistentEventCount() > 0) { nextModeRequested.Invoke(); return; }
        if (Application.CanStreamedLevelBeLoaded(nextModeScene)) SceneManager.LoadScene(nextModeScene);
        else { navigating = false; Debug.LogError("Add the next mode scene to Build Settings: " + nextModeScene, this); }
    }

    protected virtual void OnDestroy() => ResetPresentation();

    protected void ResetPresentation()
    {
        Timeline?.Kill();
        Timeline = null;
        if (Stage != null)
        {
            Stage.gameObject.SetActive(false);
            Destroy(Stage.gameObject);
        }
        Stage = null;
        navigating = false;
        if (winCard != null) winCard.DOKill();
        if (winPhotograph != null) winPhotograph.texture = null;
        if (winPanel != null) winPanel.SetActive(false);
        foreach (Object asset in ownedAssets) if (asset != null) Destroy(asset);
        ownedAssets.Clear();
        photograph = null;
    }
}
