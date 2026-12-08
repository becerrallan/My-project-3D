using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    public float speed = 15f;
    public float turnSpeed = 60f;
    private float horizontalInput;
    private float forwardInput;
    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        horizontalInput = Input.GetAxis("Horizontal");
        forwardInput = Input.GetAxis("Vertical");
    }

    void FixedUpdate()
    {
        Vector3 moveVelocity = transform.forward * (speed * forwardInput);
        rb.linearVelocity = new Vector3(moveVelocity.x, rb.linearVelocity.y, moveVelocity.z);
        rb.angularVelocity = new Vector3(0f, turnSpeed * horizontalInput * Mathf.Deg2Rad, 0f);
    }
}
