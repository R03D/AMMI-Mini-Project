using UnityEngine;
using UnityEngine.InputSystem;

[AddComponentMenu("#NVJOB/Tools/TDControl")]


///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


public class TDControl : MonoBehaviour
{
    ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


    [Header("Rotation Settings")]
    public float rotationSpeed = 180;
    public Vector2 mouseVerticaleClamp = new Vector2(-20, 20);
    public float smoothMouse = 3;

    [Header("Lift Settings")]
    public bool liftOn = true;
    public Vector2 liftClamp = new Vector2(-20, 20);
    public float smoothLift = 0.5f;

    [Header("Camera Settings")]
    public Transform camTransform;
    public Vector2 camClamp = new Vector2(-20, 20);
    public float smoothCam = 0.5f;

    //--------------

    Transform tr;
    Vector3 rotationStart, positionStart, cameraStart, velocity, target;
    float mouseX, mouseY, upCh, upChCur, upChVel, camhVel;
    float camCh, camChCur;


    ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


    void Awake()
    {
        //--------------

        tr = transform;
        rotationStart = tr.eulerAngles;
        positionStart = tr.position;
        cameraStart = camTransform != null ? camTransform.localPosition : Vector3.zero;

        //--------------
    }


    ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


    void LateUpdate()
    {
        //--------------

        Rotation();
        CameraTransform();
        if (liftOn == true) Lift();

        //--------------
    }


    ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


    void Rotation()
    {
        Vector2 mouseDelta = Mouse.current == null ? Vector2.zero : Mouse.current.delta.ReadValue();
        if (mouseDelta.sqrMagnitude > 0)
        {
            // Mouse.delta uses pixels per frame rather than legacy GetAxis increments.
            mouseX += rotationSpeed * 0.003f * mouseDelta.x;
            mouseY -= rotationSpeed * 0.003f * mouseDelta.y;
        }
        mouseY = Mathf.Clamp(mouseY, mouseVerticaleClamp.x, mouseVerticaleClamp.y);
        tr.rotation = Quaternion.Slerp(tr.rotation,
            Quaternion.Euler(mouseY, mouseX + rotationStart.y, 0), smoothMouse * Time.deltaTime);
    }

    void Lift()
    {
        float vertical = 0;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) vertical += 1;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) vertical -= 1;
        }
        upCh += vertical * 0.2f;
        upCh = Mathf.Clamp(upCh, liftClamp.x, liftClamp.y);
        upChCur = Mathf.SmoothDamp(upChCur, upCh, ref upChVel, smoothLift);
        tr.position = tr.TransformDirection(new Vector3(0, positionStart.y + upChCur, 0));
    }

    void CameraTransform()
    {
        if (camTransform == null) return;
        float scrollY = Mouse.current == null ? 0 : Mouse.current.scroll.ReadValue().y / 120f;
        camCh += scrollY * 0.5f;
        camCh = Mathf.Clamp(camCh, camClamp.x, camClamp.y);
        camChCur = Mathf.SmoothDamp(camChCur, camCh, ref camhVel, smoothCam);
        camTransform.localPosition = new Vector3(cameraStart.x, cameraStart.y, cameraStart.z + camChCur);
    }

    ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
}