using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    public float speed = 15f;
    public float reverseSpeed = 8f;
    public float acceleration = 25f;
    public float deceleration = 30f;

    [Header("Giro")]
    public float turnSpeed = 60f;
    public float minSpeedToTurn = 0.2f;

    [Header("Estabilidad")]
    public Vector3 centerOfMassOffset = new Vector3(0f, 0.3f, 0f);
    public bool keepFlatOnGround = true;
    public float groundY = 0.02f;

    private float horizontalInput;
    private float forwardInput;
    private float currentSpeed;
    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // Centrar y bajar el centro de masa para que no pivote sobre la trompa/torreta
        rb.automaticCenterOfMass = false;
        rb.centerOfMass = centerOfMassOffset;

        // En pista chata bloqueamos Y, X y Z de rotación para que el carro JAMÁS se eleve ni se incline al chocar
        if (keepFlatOnGround)
        {
            rb.constraints = RigidbodyConstraints.FreezePositionY
                           | RigidbodyConstraints.FreezeRotationX
                           | RigidbodyConstraints.FreezeRotationZ;
            rb.position = new Vector3(rb.position.x, groundY, rb.position.z);
            rb.rotation = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
        }
        else
        {
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // Evitar que los MeshColliders rígidos se enganchen y desactivar la cuña frontal (Front_angle) que elevaba el carro al chocar
        PhysicsMaterial smoothMaterial = new PhysicsMaterial("VehicleSmooth")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            if (col.gameObject.name == "Front_angle")
            {
                col.enabled = false;
                continue;
            }

            if (!col.isTrigger)
            {
                col.sharedMaterial = smoothMaterial;
            }
        }
    }

    void Update()
    {
        horizontalInput = Input.GetAxis("Horizontal");
        forwardInput = Input.GetAxis("Vertical");
    }

    void FixedUpdate()
    {
        // Aceleración y frenado suaves
        float targetSpeed = forwardInput >= 0f
            ? forwardInput * speed
            : forwardInput * reverseSpeed;

        float rate = Mathf.Abs(targetSpeed) > Mathf.Abs(currentSpeed) ? acceleration : deceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * Time.fixedDeltaTime);

        // Mantener rotación perfectamente nivelada en X y Z, girando solo en Y
        rb.angularVelocity = Vector3.zero;
        float currentYaw = rb.rotation.eulerAngles.y;
        Quaternion flatRotation = Quaternion.Euler(0f, currentYaw, 0f);
        Quaternion targetRotation = flatRotation;

        if (Mathf.Abs(currentSpeed) > minSpeedToTurn && Mathf.Abs(horizontalInput) > 0.01f)
        {
            float directionSign = Mathf.Sign(currentSpeed);
            float speedFactor = Mathf.Clamp01(Mathf.Abs(currentSpeed) / 3f);
            float turnAngle = horizontalInput * turnSpeed * directionSign * speedFactor * Time.fixedDeltaTime;
            targetRotation = Quaternion.Euler(0f, currentYaw + turnAngle, 0f);
        }

        rb.MoveRotation(targetRotation);

        // Aplicar velocidad alineada al giro, siempre pegada al suelo en pista plana
        Vector3 forward = targetRotation * Vector3.forward;
        Vector3 moveVelocity = forward * currentSpeed;
        float verticalVelocity = keepFlatOnGround ? 0f : rb.linearVelocity.y;
        rb.linearVelocity = new Vector3(moveVelocity.x, verticalVelocity, moveVelocity.z);
    }

    void OnCollisionEnter(Collision collision)
    {
        HandleObstacleBump(collision);
    }

    void OnCollisionStay(Collision collision)
    {
        HandleObstacleBump(collision);
    }

    private void HandleObstacleBump(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            // Ignorar el suelo plano (normal hacia arriba)
            if (normal.y > 0.5f)
                continue;

            Vector3 flatNormal = new Vector3(normal.x, 0f, normal.z).normalized;
            float headOn = Vector3.Dot(flatNormal, transform.forward);

            // Si chocamos de frente contra un obstáculo o muro, frenar limpio sin trepar ni buguearse
            if (headOn < -0.55f && currentSpeed > 0f)
            {
                currentSpeed = 0f;
                break;
            }
            else if (headOn > 0.55f && currentSpeed < 0f)
            {
                currentSpeed = 0f;
                break;
            }
        }
    }
}
