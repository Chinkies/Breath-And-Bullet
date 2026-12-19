using UnityEngine;
using UnityEngine.InputSystem;

[ExecuteInEditMode]
public class Zoom : MonoBehaviour
{
    Camera camera;
    public float defaultFOV = 60f;
    public float maxZoomFOV = 15f;
    [Range(0f, 1f)]
    public float currentZoom;
    public float sensitivity = 1f;

    void Awake()
    {
        camera = GetComponent<Camera>();
        if (camera)
        {
            defaultFOV = camera.fieldOfView;
        }
    }

    void Update()
    {
        if (!Application.isPlaying || camera == null)
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        // Normalize scroll wheel delta similarly to mouseScrollDelta.y.
        float scrollY = mouse.scroll.ReadValue().y / 120f;
        currentZoom += scrollY * sensitivity * 0.05f;
        currentZoom = Mathf.Clamp01(currentZoom);
        camera.fieldOfView = Mathf.Lerp(defaultFOV, maxZoomFOV, currentZoom);
    }
}