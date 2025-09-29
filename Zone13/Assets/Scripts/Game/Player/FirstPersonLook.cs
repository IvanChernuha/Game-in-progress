using UnityEngine;
using Mirror;

public class FirstPersonLook : NetworkBehaviour
{
    [Header("Refs")]
    public Transform playerBody;       // Тело персонажа (капсула)
    public Camera playerCamera;        // Камера игрока
    public Transform head;             // Опорная точка головы (например, CC_Base_Head)

    [Header("Settings")]
    public float mouseSensitivity = 200f;
    public Vector3 offset = new Vector3(0, 0.2f, 0.3f);
    public float positionSmooth = 0.3f;

    private float xRotation = 0f;
    private Vector3 currentVelocity;

    void Start()
    {
        if (!isLocalPlayer)
        {
            if (playerCamera != null)
                playerCamera.enabled = false;
            this.enabled = false;
            return;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        if (!isLocalPlayer) return;

        // ===== Mouse look =====
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        // Вращаем только камеру (вверх-вниз)
        playerCamera.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // Вращаем тело (влево-вправо)
        playerBody.Rotate(Vector3.up * mouseX);

        // ===== Position follow =====
        if (head != null)
        {
            Vector3 targetPos = head.position + head.TransformDirection(offset);
            playerCamera.transform.position = Vector3.SmoothDamp(
                playerCamera.transform.position,
                targetPos,
                ref currentVelocity,
                positionSmooth
            );
        }
    }
}
