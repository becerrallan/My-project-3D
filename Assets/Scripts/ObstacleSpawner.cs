using UnityEngine;

public class ObstacleSpawner : MonoBehaviour
{
    [Header("Referencias")]
    public Rigidbody playerRb;
    public GameObject[] obstaclePrefabs;

    [Header("Configuración de aparición")]
    public float minSpawnTime = 1.6f;
    public float maxSpawnTime = 2.8f;
    public float lateralRange = 5.5f;      // Qué tan a izquierda/derecha caen
    public float minCarSpeed = 4f;         // Solo genera si el carro se mueve
    public float obstacleLifetime = 12f;   // Segundos antes de borrarse
    public float groundY = 0.02f;

    [Header("Efecto de caída desde el camión")]
    public Transform truckVisual;
    public Vector3 dropLocalOffset = new Vector3(0f, 0.9f, -2.6f); // Parte trasera del camión
    public float fallDuration = 0.45f;
    public float arcHeight = 1.2f;
    public float bounceHeight = 0.35f;
    public float airSpinSpeed = 240f;

    private float timer;
    private Vector3 truckBaseLocalPos;
    private float truckKickTimer;

    void Awake()
    {
        // Detectar automáticamente el camión hijo (ej. Veh_Van_Green_Z) si no se asignó manual
        if (truckVisual == null && transform.childCount > 0)
        {
            truckVisual = transform.GetChild(0);
        }

        if (truckVisual != null)
        {
            truckBaseLocalPos = truckVisual.localPosition;
        }

        // Desactivar los colliders del objeto visual lanzador (ej. Veh_Van_Green_Z)
        // para que nunca choque contra muros/arcos ni frene al carro del jugador
        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            col.enabled = false;
        }
    }

    void Start()
    {
        timer = Random.Range(minSpawnTime, maxSpawnTime);
    }

    void Update()
    {
        // Animación sutil de rebote del camión cuando suelta un obstáculo
        if (truckVisual != null && truckKickTimer > 0f)
        {
            truckKickTimer = Mathf.Max(0f, truckKickTimer - Time.deltaTime);
            float t = truckKickTimer / 0.18f;
            float lift = Mathf.Sin(t * Mathf.PI) * 0.25f;
            truckVisual.localPosition = truckBaseLocalPos + new Vector3(0f, lift, 0f);
        }

        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0 || playerRb == null)
            return;

        // No generar obstáculos si el carro está detenido
        if (playerRb.linearVelocity.magnitude < minCarSpeed)
            return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            SpawnRandomObstacle();
            timer = Random.Range(minSpawnTime, maxSpawnTime);
        }
    }

    void SpawnRandomObstacle()
    {
        float sideOffset = Random.Range(-lateralRange, lateralRange);
        Vector3 landPos = transform.position + transform.right * sideOffset;
        landPos.y = groundY;

        // Verificar que haya asfalto plano de PistaCarrera justo debajo (no pasto ni muros laterales)
        if (!Physics.Raycast(landPos + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 10f))
            return;

        if (hit.collider.gameObject.name != "PistaCarrera" || hit.point.y > 0.1f)
            return;

        GameObject prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
        if (prefab == null)
            return;

        // Ajustar altura si sale la roca (cuyo pivote está en el centro)
        if (prefab.name.Contains("Rock") || prefab.name.Contains("Boulder"))
            landPos.y = groundY + 0.5f;

        // Punto de salida: compuerta trasera del camión (o desde arriba si no hay camión)
        Vector3 dropOrigin = truckVisual != null
            ? truckVisual.TransformPoint(dropLocalOffset)
            : transform.position + Vector3.up * 3.5f;

        Quaternion landRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        GameObject spawned = Instantiate(prefab, dropOrigin, landRot);

        FallingObstacle faller = spawned.AddComponent<FallingObstacle>();
        faller.Launch(
            dropOrigin,
            landPos,
            landRot,
            fallDuration,
            arcHeight,
            bounceHeight,
            airSpinSpeed,
            obstacleLifetime
        );

        // Pequeño salto visual del camión al soltar el obstáculo
        truckKickTimer = 0.18f;
    }
}