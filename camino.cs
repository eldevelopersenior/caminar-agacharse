using UnityEngine;

/// <summary>
/// PlayerController estilo Counter-Strike para Unity.
/// Movimiento con aceleración, fricción, salto con Coyote Time, agachado suave y protección de techo.
/// Usa exclusivamente CharacterController.Move.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float crouchSpeedMultiplier = 0.5f;
    [SerializeField] private float acceleration = 10f;
    [SerializeField] private float deceleration = 10f;
    [SerializeField] private float airControl = 0.3f;

    [Header("Cámara")]
    [SerializeField] private Transform playerCamera;               // si no se asigna, usará Camera.main

    [Header("Salto y Gravedad")]
    [SerializeField] private float jumpHeight = 1.0f;              // altura del salto (en unidades)
    [SerializeField] private float gravity = -15f;                 // aceleración gravitatoria (negativa)
    [SerializeField] private float coyoteTime = 0.15f;             // ventana para saltar tras abandonar el suelo

    [Header("Agachado")]
    [SerializeField] private float standingHeight = 2f;
    [SerializeField] private float crouchHeight = 1f;
    [SerializeField] private float crouchTransitionSpeed = 10f;
    [SerializeField] private float crouchCheckRadius = 0.5f;
    [SerializeField] private float crouchCheckDistance = 2f;       // distancia para detectar techo al levantarse

    // Componentes internos
    private CharacterController controller;

    // Estados de movimiento
    private Vector3 currentHorizontalVelocity;
    private float verticalVelocity;
    private float coyoteTimeCounter;
    private bool jumpRequested;

    // Input en bruto
    private float moveInputX;
    private float moveInputZ;
    private bool isCrouching;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (playerCamera == null)
        {
            Camera cam = Camera.main;
            if (cam != null) playerCamera = cam.transform;
        }

        // Inicializar altura y centro
        controller.height = standingHeight;
        controller.center = new Vector3(0, standingHeight / 2f, 0);
    }

    private void Update()
    {
        ReadInput();
        HandleCrouch();
        HandleGravityAndJump();
        ApplyMovement();
    }

    private void ReadInput()
    {
        moveInputX = Input.GetAxisRaw("Horizontal");
        moveInputZ = Input.GetAxisRaw("Vertical");

        if (Input.GetButtonDown("Jump"))
            jumpRequested = true;

        isCrouching = Input.GetKey(KeyCode.LeftControl);
    }

    /// <summary>
    /// Cambia suavemente la altura y el centro del CharacterController.
    /// No se modifica transform.position directamente, por lo que las colisiones con el suelo se mantienen correctas.
    /// </summary>
    private void HandleCrouch()
    {
        float desiredHeight = isCrouching ? crouchHeight : standingHeight;
        Vector3 desiredCenter = new Vector3(0, desiredHeight / 2f, 0);

        // Si intenta levantarse, comprobar que no haya un obstáculo sobre la cápsula
        if (!isCrouching && CheckCeilingObstacle(standingHeight - controller.height))
        {
            // Bloqueado: se mantiene agachado
            desiredHeight = crouchHeight;
            desiredCenter = new Vector3(0, crouchHeight / 2f, 0);
            isCrouching = true; // forzamos el estado agachado hasta que desaparezca el obstáculo
        }

        // Interpolación de altura y centro
        controller.height = Mathf.Lerp(controller.height, desiredHeight, crouchTransitionSpeed * Time.deltaTime);
        controller.center = Vector3.Lerp(controller.center, desiredCenter, crouchTransitionSpeed * Time.deltaTime);
    }

    /// <summary>
    /// Comprueba si hay un obstáculo en la parte superior que impida alcanzar la altura completa.
    /// </summary>
    private bool CheckCeilingObstacle(float heightIncrease)
    {
        if (heightIncrease <= 0f) return false;

        float radius = controller.radius;
        float currentHeight = controller.height;
        Vector3 topPoint = transform.position + controller.center + Vector3.up * (currentHeight * 0.5f - radius);

        return Physics.SphereCast(topPoint, radius, Vector3.up, out _, heightIncrease);
    }

    /// <summary>
    /// Gravedad, Coyote Time y salto.
    /// </summary>
    private void HandleGravityAndJump()
    {
        bool isGrounded = controller.isGrounded;

        // --- Coyote Time ---
        if (isGrounded)
        {
            coyoteTimeCounter = coyoteTime;
            // Mantener una pequeña velocidad hacia abajo para mejorar la detección de suelo
            if (verticalVelocity < 0f)
                verticalVelocity = -2f;
        }
        else
        {
            coyoteTimeCounter -= Time.deltaTime;
        }

        // --- Salto ---
        if (jumpRequested)
        {
            if (coyoteTimeCounter > 0f)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                coyoteTimeCounter = 0f;
            }
            jumpRequested = false;
        }

        // --- Gravedad ---
        if (!isGrounded)
        {
            verticalVelocity += gravity * Time.deltaTime;
        }
    }

    /// <summary>
    /// Calcula la velocidad horizontal con aceleración/fricción,
    /// la combina con la velocidad vertical y aplica CharacterController.Move.
    /// </summary>
    private void ApplyMovement()
    {
        // ---- Dirección deseada según input y cámara ----
        Vector3 targetHorizontalVelocity = Vector3.zero;
        Vector3 moveInput = new Vector3(moveInputX, 0f, moveInputZ);

        if (moveInput.sqrMagnitude > 0.01f)
        {
            moveInput.Normalize();

            Vector3 forward, right;
            if (playerCamera != null)
            {
                forward = playerCamera.forward;
                right = playerCamera.right;
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
            }
            else
            {
                forward = transform.forward;
                right = transform.right;
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();
            }

            Vector3 desiredDirection = (forward * moveInput.z + right * moveInput.x).normalized;
            float speed = isCrouching ? moveSpeed * crouchSpeedMultiplier : moveSpeed;
            targetHorizontalVelocity = desiredDirection * speed;
        }

        // ---- Aceleración / Fricción ----
        if (targetHorizontalVelocity.sqrMagnitude > 0.01f)
        {
            float controlFactor = controller.isGrounded ? 1f : airControl;
            float accelRate = acceleration * controlFactor;
            currentHorizontalVelocity = Vector3.MoveTowards(
                currentHorizontalVelocity,
                targetHorizontalVelocity,
                accelRate * Time.deltaTime
            );
        }
        else
        {
            float decelFactor = controller.isGrounded ? 1f : airControl;
            float decelRate = deceleration * decelFactor;
            currentHorizontalVelocity = Vector3.MoveTowards(
                currentHorizontalVelocity,
                Vector3.zero,
                decelRate * Time.deltaTime
            );
        }

        // ---- Movimiento total ----
        Vector3 totalVelocity = currentHorizontalVelocity + Vector3.up * verticalVelocity;
        CollisionFlags collisionFlags = controller.Move(totalVelocity * Time.deltaTime);

        // ---- Protección de techo: si chocamos contra un techo mientras subimos, cortar la velocidad vertical ----
        if ((collisionFlags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }
    }
}
