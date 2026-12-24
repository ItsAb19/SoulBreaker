using UnityEngine;

// Regular frames come from the sheet. On a cancel, draw the joints between the
// outgoing pose and the new action, so no two sprites are ever cross-faded.
[RequireComponent(typeof(SpriteRenderer))]
public sealed class KatanaView : MonoBehaviour
{
    [SerializeField] Sprite[] fighter;
    [SerializeField] Sprite[] ronin;

    readonly KatanaPixels ink = new KatanaPixels();
    SpriteRenderer display;
    Sprite transition;
    Texture2D canvas;
    KatanaPose current, start;
    bool initialized, alternate;
    float elapsed, flash;

    void Awake()
    {
        display = GetComponent<SpriteRenderer>();
        canvas = new Texture2D(KatanaPixels.Width,KatanaPixels.Height,TextureFormat.RGBA32,false) {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Katana in-between"
        };
        transition = Sprite.Create(canvas,new Rect(0,0,canvas.width,canvas.height),
            new Vector2(KatanaPixels.PivotX/(float)canvas.width,KatanaPixels.PivotY/(float)canvas.height),
            KatanaMoves.PixelsPerUnit,0,SpriteMeshType.FullRect);
    }

    public void Swap() => alternate = !alternate;
    public void Flash() => flash = KatanaMoves.Blend;

    public void Begin()
    {
        start = current;
        elapsed = 0;
    }

    public void Display(KatanaMove move, float age, int facing, float dt)
    {
        display.flipX = facing < 0;
        KatanaClip clip = KatanaMoves.Get(move);
        float f = age*clip.fps;
        int frame = Mathf.Min(clip.frames-1,Mathf.FloorToInt(f+.0001f));
        bool longFall = move == KatanaMove.Fall && f>=clip.frames;
        var target = KatanaPose.Sample(move,longFall ? f : frame);
        elapsed += dt;
        float blend = Mathf.SmoothStep(0,1,elapsed / KatanaMoves.Blend);
        if (!initialized) { initialized = true; elapsed = KatanaMoves.Blend; blend = 1; }
        current = blend<1 ? KatanaPose.Mix(start,target,blend) : target;
        var sheet = alternate ? ronin : fighter;
        int index = KatanaMoves.StartIndex(move)+frame;
        if (blend>=1 && !longFall && flash<=0 && sheet!=null && index<sheet.Length && sheet[index])
        {
            display.sprite = sheet[index];
            return;
        }

        ink.Draw(current,move,frame,alternate,flash>0);
        flash = Mathf.Max(0,flash-dt);
        canvas.SetPixels32(ink.pixels);
        canvas.Apply(false,false);
        display.sprite = transition;
    }

    void OnDestroy()
    {
        if (transition) Destroy(transition);
        if (canvas) Destroy(canvas);
    }

#if UNITY_EDITOR
    public void AssignSheets(Sprite[] primary, Sprite[] secondary)
    {
        fighter = primary;
        ronin = secondary;
        GetComponent<SpriteRenderer>().sprite = primary[0];
    }
#endif
}
