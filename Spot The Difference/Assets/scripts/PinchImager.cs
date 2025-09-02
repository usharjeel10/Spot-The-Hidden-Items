using UnityEngine;
using UnityEngine.EventSystems;

public class PinchImager : MonoBehaviour,
    IScrollHandler, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler
{
    [Header("References")]
    public RectTransform clampParent;      // Leave null to use this RectTransform's parent
    public Camera uiCamera;                // Leave null for Screen Space - Overlay

    [Header("Zoom")]
    public float minZoom = 0.5f;
    public float maxZoom = 3f;
    public float pinchSensitivity = 0.005f;  // smaller = slower pinch
    public float scrollSensitivity = 0.1f;   // mouse wheel

    [Header("Pan")]
    public bool enableMousePan = true;     // Editor convenience

    RectTransform rect;
    bool pinching;
    float lastPinchDist;
    Vector2 lastDragPos;

    void Awake()
    {
        rect = GetComponent<RectTransform>();
        if (clampParent == null && rect.parent is RectTransform pr) clampParent = pr;
    }

    // ====== Mouse wheel zoom (Editor/PC) ======
    public void OnScroll(PointerEventData eventData)
    {
        float delta = eventData.scrollDelta.y * scrollSensitivity;
        float target = Mathf.Clamp(rect.localScale.x * (1f + delta), minZoom, maxZoom);
        ZoomAroundScreenPoint(target, eventData.position);
        ClampInsideParent();
    }

    // ====== Touch: begin/end & drag ======
    public void OnPointerDown(PointerEventData eventData)
    {
        if (Input.touchCount >= 2)
        {
            pinching = true;
            lastPinchDist = TouchDistance();
        }
        lastDragPos = eventData.position;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (Input.touchCount < 2) pinching = false;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        lastDragPos = eventData.position;
    }

    public void OnDrag(PointerEventData eventData)
    {
        // Two-finger pinch zoom
        if (Input.touchCount >= 2)
        {
            if (!pinching)
            {
                pinching = true;
                lastPinchDist = TouchDistance();
                return;
            }

            float curr = TouchDistance();
            float diff = curr - lastPinchDist;
            lastPinchDist = curr;

            float target = Mathf.Clamp(rect.localScale.x + diff * pinchSensitivity, minZoom, maxZoom);
            Vector2 mid = (Input.GetTouch(0).position + Input.GetTouch(1).position) * 0.5f;

            ZoomAroundScreenPoint(target, mid);
            ClampInsideParent();
            return;
        }

        // One-finger pan (and optional mouse drag in Editor)
        if (enableMousePan || Input.touchSupported)
        {
            Vector2 delta = eventData.position - lastDragPos;
            rect.anchoredPosition += delta;
            lastDragPos = eventData.position;
            ClampInsideParent();
        }
    }

    // ====== Helpers ======
    float TouchDistance()
    {
        Touch a = Input.GetTouch(0);
        Touch b = Input.GetTouch(1);
        return (a.position - b.position).magnitude;
    }

    void ZoomAroundScreenPoint(float targetUniformScale, Vector2 screenPoint)
    {
        Camera cam = uiCamera; // null is fine for Screen Space - Overlay
        RectTransform parent = clampParent != null ? clampParent : rect.parent as RectTransform;

        // world point under the pointer BEFORE scaling
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(rect, screenPoint, cam, out var preWorld))
            return;

        // apply scale
        rect.localScale = new Vector3(targetUniformScale, targetUniformScale, 1f);

        // world point under the pointer AFTER scaling
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(rect, screenPoint, cam, out var postWorld))
            return;

        // convert world delta into parent-local delta, then move by that amount
        Vector3 worldDelta = preWorld - postWorld;
        Vector3 localDelta = parent != null ? parent.InverseTransformVector(worldDelta) : worldDelta;
        rect.anchoredPosition += (Vector2)localDelta;
    }


    void ClampInsideParent()
    {
        if (clampParent == null) return;

        // compute bounds in parent local space (anchor/pivot agnostic)
        Vector3[] childCorners = new Vector3[4];
        Vector3[] parentCorners = new Vector3[4];
        rect.GetWorldCorners(childCorners);
        clampParent.GetWorldCorners(parentCorners);

        for (int i = 0; i < 4; i++)
        {
            childCorners[i] = clampParent.InverseTransformPoint(childCorners[i]);
            parentCorners[i] = clampParent.InverseTransformPoint(parentCorners[i]);
        }

        float pMinX = parentCorners[0].x, pMinY = parentCorners[0].y;
        float pMaxX = parentCorners[2].x, pMaxY = parentCorners[2].y;

        float cMinX = Mathf.Min(childCorners[0].x, childCorners[2].x);
        float cMaxX = Mathf.Max(childCorners[0].x, childCorners[2].x);
        float cMinY = Mathf.Min(childCorners[0].y, childCorners[2].y);
        float cMaxY = Mathf.Max(childCorners[0].y, childCorners[2].y);

        float dx = 0f, dy = 0f;

        // Only clamp if the child is larger than the parent on that axis.
        if ((cMaxX - cMinX) > (pMaxX - pMinX))
        {
            if (cMinX > pMinX) dx = pMinX - cMinX;   // nudge left
            if (cMaxX < pMaxX) dx = pMaxX - cMaxX;   // nudge right
        }
        // else: leave X as-is (don’t auto-center)

        if ((cMaxY - cMinY) > (pMaxY - pMinY))
        {
            if (cMinY > pMinY) dy = pMinY - cMinY;   // nudge down
            if (cMaxY < pMaxY) dy = pMaxY - cMaxY;   // nudge up
        }
        // else: leave Y as-is (don’t auto-center)

        // apply correction in parent-local space
        rect.localPosition += new Vector3(dx, dy, 0f);
    }
}