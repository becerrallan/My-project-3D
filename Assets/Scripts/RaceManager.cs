using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

public class RaceManager : MonoBehaviour
{
    [Header("Configuración de Carrera")]
    public int totalLaps = 2;
    public int splineSamples = 128;

    [Header("Referencias (se detectan automáticamente si están vacías)")]
    public SplineContainer trackSpline;
    public Transform finishLine;
    public PlayerController playerController;
    public ObstacleSpawner obstacleSpawner;

    private Vector3[] samplePoints;
    private float finishT;
    private int checkpointStage; // 0 = inicio, 1 = 25%, 2 = 50%, 3 = 75%
    private int completedLaps;
    private float raceTime;
    private bool raceFinished;
    private float bannerTimer;
    private string bannerMessage = "";

    private Rigidbody playerRb;
    private Vector3 startCarPos;
    private Quaternion startCarRot;

    // Estilos HUD cacheados
    private Texture2D panelBgTex;
    private Texture2D accentBgTex;
    private Texture2D buttonBgTex;
    private Texture2D buttonHoverTex;
    private GUIStyle hudBoxStyle;
    private GUIStyle hudLapStyle;
    private GUIStyle hudTimeStyle;
    private GUIStyle bannerStyle;
    private GUIStyle finishTitleStyle;
    private GUIStyle finishSubStyle;
    private GUIStyle buttonStyle;
    private bool stylesReady;

    void Start()
    {
        if (trackSpline == null)
            trackSpline = GetComponent<SplineContainer>();
        if (trackSpline == null)
            trackSpline = FindFirstObjectByType<SplineContainer>();

        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();

        if (playerController != null)
        {
            playerRb = playerController.GetComponent<Rigidbody>();
            startCarPos = playerController.transform.position;
            startCarRot = playerController.transform.rotation;
        }

        if (obstacleSpawner == null)
            obstacleSpawner = FindFirstObjectByType<ObstacleSpawner>();

        if (finishLine == null)
        {
            GameObject arco = GameObject.Find("ArcoMeta");
            if (arco != null)
                finishLine = arco.transform;
        }

        BuildSplineSamples();
    }

    void OnDestroy()
    {
        if (panelBgTex != null) Destroy(panelBgTex);
        if (accentBgTex != null) Destroy(accentBgTex);
        if (buttonBgTex != null) Destroy(buttonBgTex);
        if (buttonHoverTex != null) Destroy(buttonHoverTex);
    }

    private void BuildSplineSamples()
    {
        if (trackSpline == null || trackSpline.Spline == null || trackSpline.Spline.Count < 3)
            return;

        int count = Mathf.Max(32, splineSamples);
        samplePoints = new Vector3[count];
        Spline spline = trackSpline.Spline;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            spline.Evaluate(t, out float3 localPos, out _, out _);
            Vector3 worldPos = trackSpline.transform.TransformPoint(new Vector3(localPos.x, 0f, localPos.z));
            worldPos.y = 0f;
            samplePoints[i] = worldPos;
        }

        if (finishLine != null)
        {
            finishT = GetClosestSplineT(finishLine.position);
        }
        else
        {
            finishT = 0f;
        }
    }

    private float GetClosestSplineT(Vector3 worldPos)
    {
        if (samplePoints == null || samplePoints.Length == 0)
            return 0f;

        Vector3 flatPos = new Vector3(worldPos.x, 0f, worldPos.z);
        int bestIdx = 0;
        float bestSqr = float.MaxValue;

        for (int i = 0; i < samplePoints.Length; i++)
        {
            float sqr = (samplePoints[i] - flatPos).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                bestIdx = i;
            }
        }

        return (float)bestIdx / samplePoints.Length;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Application.Quit();
        }

        if (bannerTimer > 0f)
            bannerTimer -= Time.deltaTime;

        if (raceFinished)
        {
            // Frenar el carro suavemente después de cruzar la meta
            if (playerRb != null)
            {
                Vector3 vel = playerRb.linearVelocity;
                vel = Vector3.MoveTowards(vel, Vector3.zero, 25f * Time.deltaTime);
                playerRb.linearVelocity = new Vector3(vel.x, 0f, vel.z);
                playerRb.angularVelocity = Vector3.zero;
            }

            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return))
            {
                RestartRace();
            }
            return;
        }

        raceTime += Time.deltaTime;

        if (playerController == null || samplePoints == null)
            return;

        float playerT = GetClosestSplineT(playerController.transform.position);
        float relProgress = ((playerT - finishT) % 1f + 1f) % 1f;

        // Checkpoints secuenciales a lo largo del circuito (evita contar vueltas en falso o en reversa)
        if (checkpointStage == 0 && relProgress >= 0.20f && relProgress <= 0.40f)
        {
            checkpointStage = 1;
        }
        else if (checkpointStage == 1 && relProgress >= 0.45f && relProgress <= 0.65f)
        {
            checkpointStage = 2;
        }
        else if (checkpointStage == 2 && relProgress >= 0.70f && relProgress <= 0.90f)
        {
            checkpointStage = 3;
        }
        else if (checkpointStage == 3 && relProgress < 0.15f)
        {
            // Cruzó la meta completando la vuelta entera
            checkpointStage = 0;
            completedLaps++;

            if (completedLaps >= totalLaps)
            {
                FinishRace();
            }
            else if (completedLaps == totalLaps - 1)
            {
                bannerMessage = "¡ÚLTIMA VUELTA!";
                bannerTimer = 2.6f;
            }
        }
    }

    private void FinishRace()
    {
        raceFinished = true;
        bannerTimer = 0f;

        if (playerController != null)
            playerController.enabled = false;

        if (obstacleSpawner != null)
            obstacleSpawner.enabled = false;

        // Limpiar obstáculos que estén cayendo en ese momento
        foreach (FallingObstacle obs in FindObjectsByType<FallingObstacle>(FindObjectsSortMode.None))
        {
            Destroy(obs.gameObject);
        }
    }

    public void RestartRace()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.buildIndex >= 0)
        {
            SceneManager.LoadScene(activeScene.buildIndex);
            return;
        }

        // Respaldo por si la escena no está en Build Settings: reinicia estado y posición
        completedLaps = 0;
        checkpointStage = 0;
        raceTime = 0f;
        raceFinished = false;
        bannerTimer = 0f;

        if (playerController != null)
        {
            playerController.transform.SetPositionAndRotation(startCarPos, startCarRot);
            if (playerRb != null)
            {
                playerRb.linearVelocity = Vector3.zero;
                playerRb.angularVelocity = Vector3.zero;
            }
            playerController.enabled = true;
        }

        if (obstacleSpawner != null)
            obstacleSpawner.enabled = true;
    }

    private string FormatTime(float seconds)
    {
        int mins = Mathf.FloorToInt(seconds / 60f);
        float secs = seconds % 60f;
        return $"{mins:00}:{secs:00.0}";
    }

    private Texture2D MakeColorTex(Color color)
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, color);
        tex.Apply();
        return tex;
    }

    private void InitStyles()
    {
        if (stylesReady) return;
        stylesReady = true;

        panelBgTex = MakeColorTex(new Color(0.07f, 0.09f, 0.13f, 0.82f));
        accentBgTex = MakeColorTex(new Color(0.86f, 0.14f, 0.14f, 0.92f));
        buttonBgTex = MakeColorTex(new Color(0.16f, 0.64f, 0.28f, 0.96f));
        buttonHoverTex = MakeColorTex(new Color(0.20f, 0.76f, 0.34f, 1f));

        hudBoxStyle = new GUIStyle(GUI.skin.box);
        hudBoxStyle.normal.background = panelBgTex;
        hudBoxStyle.padding = new RectOffset(16, 16, 12, 12);

        hudLapStyle = new GUIStyle(GUI.skin.label);
        hudLapStyle.fontSize = 26;
        hudLapStyle.fontStyle = FontStyle.Bold;
        hudLapStyle.normal.textColor = Color.white;

        hudTimeStyle = new GUIStyle(GUI.skin.label);
        hudTimeStyle.fontSize = 18;
        hudTimeStyle.normal.textColor = new Color(0.95f, 0.85f, 0.35f);

        bannerStyle = new GUIStyle(GUI.skin.box);
        bannerStyle.normal.background = accentBgTex;
        bannerStyle.fontSize = 30;
        bannerStyle.fontStyle = FontStyle.Bold;
        bannerStyle.alignment = TextAnchor.MiddleCenter;
        bannerStyle.normal.textColor = Color.white;

        finishTitleStyle = new GUIStyle(GUI.skin.label);
        finishTitleStyle.fontSize = 36;
        finishTitleStyle.fontStyle = FontStyle.Bold;
        finishTitleStyle.alignment = TextAnchor.MiddleCenter;
        finishTitleStyle.normal.textColor = new Color(1f, 0.85f, 0.25f);

        finishSubStyle = new GUIStyle(GUI.skin.label);
        finishSubStyle.fontSize = 21;
        finishSubStyle.alignment = TextAnchor.MiddleCenter;
        finishSubStyle.normal.textColor = Color.white;

        buttonStyle = new GUIStyle(GUI.skin.button);
        buttonStyle.normal.background = buttonBgTex;
        buttonStyle.hover.background = buttonHoverTex;
        buttonStyle.active.background = buttonHoverTex;
        buttonStyle.fontSize = 22;
        buttonStyle.fontStyle = FontStyle.Bold;
        buttonStyle.normal.textColor = Color.white;
        buttonStyle.hover.textColor = Color.white;
    }

    void OnGUI()
    {
        InitStyles();

        // HUD superior izquierdo (Vuelta y Tiempo)
        int displayLap = Mathf.Min(completedLaps + 1, totalLaps);
        Rect hudRect = new Rect(20, 20, 230, 82);
        GUI.Box(hudRect, GUIContent.none, hudBoxStyle);
        GUI.Label(new Rect(36, 28, 200, 36), $"VUELTA  {displayLap} / {totalLaps}", hudLapStyle);
        GUI.Label(new Rect(36, 64, 200, 28), $"TIEMPO  {FormatTime(raceTime)}", hudTimeStyle);

        // Aviso temporal al iniciar última vuelta
        if (bannerTimer > 0f && !raceFinished)
        {
            float bw = 340f;
            Rect bRect = new Rect((Screen.width - bw) * 0.5f, 36f, bw, 58f);
            GUI.Box(bRect, bannerMessage, bannerStyle);
        }

        // Pantalla de fin de carrera al completar las 2 vueltas
        if (raceFinished)
        {
            float w = 480f;
            float h = 270f;
            Rect panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(panel, GUIContent.none, hudBoxStyle);

            GUI.Label(new Rect(panel.x, panel.y + 26, w, 48), "¡CARRERA TERMINADA!", finishTitleStyle);
            GUI.Label(new Rect(panel.x, panel.y + 84, w, 34), $"Completaste las {totalLaps} vueltas", finishSubStyle);
            GUI.Label(new Rect(panel.x, panel.y + 122, w, 34), $"Tiempo total: {FormatTime(raceTime)}", finishSubStyle);

            Rect btnRect = new Rect(panel.x + (w - 230f) * 0.5f, panel.y + 178, 230f, 52f);
            if (GUI.Button(btnRect, "Jugar de Nuevo", buttonStyle))
            {
                RestartRace();
            }
        }
    }
}
