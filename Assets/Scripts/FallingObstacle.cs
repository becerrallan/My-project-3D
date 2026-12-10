using UnityEngine;

public class FallingObstacle : MonoBehaviour
{
    private Vector3 startPos;
    private Vector3 targetPos;
    private Quaternion finalRotation;
    private Vector3 finalScale;
    private Vector3 spinAxis;

    private float fallDuration;
    private float arcHeight;
    private float bounceHeight;
    private float bounceDuration;
    private float spinSpeed;
    private float totalLifetime;

    private float elapsed;
    private bool landed;
    private Collider[] colliders;

    public void Launch(
        Vector3 fromPos,
        Vector3 landPos,
        Quaternion landRot,
        float fallTime,
        float extraArcHeight,
        float landBounceHeight,
        float airSpinSpeed,
        float lifetime)
    {
        startPos = fromPos;
        targetPos = landPos;
        finalRotation = landRot;
        finalScale = transform.localScale;
        spinAxis = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.5f, 0.5f), Random.Range(-1f, 1f)).normalized;
        if (spinAxis.sqrMagnitude < 0.01f)
            spinAxis = Vector3.right;

        fallDuration = Mathf.Max(0.15f, fallTime);
        arcHeight = Mathf.Max(0f, extraArcHeight);
        bounceHeight = Mathf.Max(0f, landBounceHeight);
        bounceDuration = 0.16f;
        spinSpeed = airSpinSpeed;
        totalLifetime = Mathf.Max(fallDuration + bounceDuration + 1f, lifetime);

        elapsed = 0f;
        landed = false;

        // Mantener colliders desactivados mientras cae para evitar golpes en el aire
        colliders = GetComponentsInChildren<Collider>();
        SetCollidersEnabled(false);

        transform.position = startPos;
        transform.localScale = finalScale * 0.35f;
    }

    void Update()
    {
        elapsed += Time.deltaTime;

        // Fase 1: Caída parabólica saliendo desde atrás del camión
        if (elapsed < fallDuration)
        {
            float t = elapsed / fallDuration;
            // Curva de gravedad (acelera al caer) + pequeño impulso inicial hacia arriba
            Vector3 pos = Vector3.Lerp(startPos, targetPos, t);
            float gravityArc = 4f * t * (1f - t) * arcHeight;
            float dropCurve = Mathf.Lerp(startPos.y, targetPos.y, t * t) + gravityArc;
            pos.y = dropCurve;
            transform.position = pos;

            // Crece rápido al salir de la compuerta del camión (evita aparición brusca)
            float scaleT = Mathf.Clamp01(t / 0.25f);
            transform.localScale = Vector3.Lerp(finalScale * 0.35f, finalScale, scaleT);

            // Giro suave en el aire mientras cae
            transform.Rotate(spinAxis, spinSpeed * Time.deltaTime, Space.Self);
            return;
        }

        // Al tocar el suelo: activar colliders y enderezar el obstáculo
        if (!landed)
        {
            landed = true;
            transform.localScale = finalScale;
            transform.rotation = finalRotation;
            SetCollidersEnabled(true);
        }

        // Fase 2: Pequeño rebote al golpear el asfalto
        float bounceElapsed = elapsed - fallDuration;
        if (bounceElapsed < bounceDuration)
        {
            float bt = bounceElapsed / bounceDuration;
            float hop = Mathf.Sin(bt * Mathf.PI) * bounceHeight;
            transform.position = targetPos + Vector3.up * hop;
            return;
        }

        transform.position = targetPos;

        // Fase 3: Encoger suavemente en el último medio segundo antes de desaparecer
        float remaining = totalLifetime - elapsed;
        if (remaining <= 0f)
        {
            Destroy(gameObject);
        }
        else if (remaining < 0.4f)
        {
            float fadeT = Mathf.Clamp01(remaining / 0.4f);
            transform.localScale = finalScale * fadeT;
        }
    }

    private void SetCollidersEnabled(bool enabled)
    {
        if (colliders == null) return;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = enabled;
        }
    }
}
