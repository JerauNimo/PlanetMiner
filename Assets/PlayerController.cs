using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Contrôle FPS planétaire compatible avec le nouveau Input System.
/// Gravité centrée sur la planète + déplacement FPS sans CharacterController.
/// Ajoute : saut analogique, limite de vitesse, anti-glissement sur pente, coyote time.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Planet Settings")]
    public Transform planet;
    public float gravityStrength = 30f;

    [Header("Movement Settings")]
    public float walkSpeed = 6f;
    public float sprintSpeed = 10f;
    public float jumpForce = 10f;
    public float maxVelocity = 20f;
    public float rotationSpeed = 5f;

    [Header("Slope Handling")]
    [Tooltip("Angle maximum (en degrés) avant de glisser")]
    public float slopeLimit = 55f;
    [Tooltip("Force appliquée vers le sol pour empêcher de glisser sur pente raide")]
    public float stickToGroundForce = 8f;

    [Header("Camera Settings")]
    public Transform playerCamera;
    public float lookSensitivity = 1.5f;
    public float maxLookAngle = 80f;

    [Header("Jump Settings")]
    public float maxJumpTime = 0.3f;      // Durée max d’un saut tenu
    public float jumpHoldForce = 15f;     // Force appliquée pendant un saut maintenu
    public float coyoteTime = 0.2f;       // Temps de grâce après avoir quitté le sol

    private Rigidbody rb;
    private InputSystem_Actions controls;
    private Vector2 moveInput;
    private Vector2 lookInput;
    private bool jumpHeld;
    private bool jumpPressed;
    private bool sprintHeld;

    private float verticalLookRotation;
    private bool isGrounded;
    private bool isOnSlope;
    private float currentJumpTime;
    private float lastGroundedTime; // 🦊 pour le coyote time

    void Awake()
    {
        controls = new InputSystem_Actions();

        // Bind input actions
        controls.Player.Move.performed += ctx => moveInput = ctx.ReadValue<Vector2>();
        controls.Player.Move.canceled += ctx => moveInput = Vector2.zero;

        controls.Player.Look.performed += ctx => lookInput = ctx.ReadValue<Vector2>();
        controls.Player.Look.canceled += ctx => lookInput = Vector2.zero;

        controls.Player.Jump.performed += ctx => { jumpPressed = true; jumpHeld = true; };
        controls.Player.Jump.canceled += ctx => jumpHeld = false;

        controls.Player.Sprint.performed += ctx => sprintHeld = ctx.ReadValueAsButton();
        controls.Player.Sprint.canceled += ctx => sprintHeld = false;
    }

    void OnEnable() => controls.Enable();
    void OnDisable() => controls.Disable();

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
    }

    void Update()
    {
        HandleCamera();
        HandleJumpInput();
        HandleMovement();
    }

    void FixedUpdate()
    {
        ApplyGravity();
        AlignToPlanetNormal();
        ApplyVelocityLimit();
        StickToGroundIfNeeded();
    }

    // ================================
    // === CAMERA
    // ================================
    void HandleCamera()
    {
        transform.Rotate(Vector3.up * lookInput.x * lookSensitivity);

        verticalLookRotation -= lookInput.y * lookSensitivity;
        verticalLookRotation = Mathf.Clamp(verticalLookRotation, -maxLookAngle, maxLookAngle);
        playerCamera.localRotation = Quaternion.Euler(verticalLookRotation, 0f, 0f);
    }

    // ================================
    // === DÉPLACEMENT
    // ================================
    void HandleMovement()
    {
        Vector3 moveDir = (transform.forward * moveInput.y + transform.right * moveInput.x).normalized;
        float currentSpeed = sprintHeld ? sprintSpeed : walkSpeed;

        if (isOnSlope)
        {
            if (Physics.Raycast(transform.position, -transform.up, out RaycastHit slopeHit, 2f))
            {
                Vector3 slopeNormal = slopeHit.normal;
                moveDir = Vector3.ProjectOnPlane(moveDir, slopeNormal).normalized;
            }
        }

        Vector3 moveVelocity = moveDir * currentSpeed;
        Vector3 newPos = rb.position + moveVelocity * Time.deltaTime;
        rb.MovePosition(newPos);
    }

    // ================================
    // === GRAVITÉ PLANÉTAIRE
    // ================================
    void ApplyGravity()
    {
        if (!planet) return;
        Vector3 gravityDir = (planet.position - transform.position).normalized;
        rb.AddForce(gravityDir * gravityStrength, ForceMode.Acceleration);
    }

    // ================================
    // === ALIGNEMENT AVEC LA PLANÈTE
    // ================================
    void AlignToPlanetNormal()
    {
        if (!planet) return;
        Vector3 gravityUp = (transform.position - planet.position).normalized;
        Quaternion targetRotation = Quaternion.FromToRotation(transform.up, gravityUp) * transform.rotation;
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
    }

    // ================================
    // === SAUT (avec Coyote Time + analogique)
    // ================================
    void HandleJumpInput()
    {
        bool wasGrounded = isGrounded;
        isGrounded = Physics.Raycast(transform.position, -transform.up, out RaycastHit hit, 2f);

        // Détection de pente
        if (isGrounded)
        {
            float slopeAngle = Vector3.Angle(hit.normal, transform.up);
            isOnSlope = slopeAngle > 0.1f && slopeAngle < slopeLimit;
            lastGroundedTime = Time.time; // 🦊 Mémorise le dernier moment où le joueur était au sol
        }
        else
        {
            isOnSlope = false;
        }

        // 🦊 Coyote time : permet de sauter même si on vient juste de quitter le sol
        bool canCoyoteJump = (Time.time - lastGroundedTime) <= coyoteTime;

        // Début du saut
        if (jumpPressed && (isGrounded || canCoyoteJump))
        {
            rb.AddForce(transform.up * jumpForce, ForceMode.VelocityChange);
            currentJumpTime = 0f;
            lastGroundedTime = 0f; // on empêche un double coyote jump
        }

        // Saut maintenu (analogique)
        if (jumpHeld && !isGrounded && currentJumpTime < maxJumpTime)
        {
            rb.AddForce(transform.up * jumpHoldForce * Time.deltaTime, ForceMode.Acceleration);
            currentJumpTime += Time.deltaTime;
        }

        // reset du flag "jumpPressed" à la fin du frame
        jumpPressed = false;
    }

    // ================================
    // === LIMITE DE VITESSE
    // ================================
    void ApplyVelocityLimit()
    {
        if (rb.linearVelocity.magnitude > maxVelocity)
        {
            rb.linearVelocity = rb.linearVelocity.normalized * maxVelocity;
        }
    }

    // ================================
    // === ANTI-GLISSEMENT SUR PENTES
    // ================================
    void StickToGroundIfNeeded()
    {
        if (isGrounded && !jumpHeld)
        {
            if (Physics.Raycast(transform.position, -transform.up, out RaycastHit hit, 2f))
            {
                float slopeAngle = Vector3.Angle(hit.normal, transform.up);
                if (slopeAngle > slopeLimit)
                {
                    rb.AddForce(-transform.up * stickToGroundForce, ForceMode.Acceleration);
                }
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        if (planet)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, planet.position);
        }
    }
}
