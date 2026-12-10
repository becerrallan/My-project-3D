using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

[ExecuteAlways]
[RequireComponent(typeof(SplineContainer))]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(MeshCollider))]
public class RaceTrackBuilder : MonoBehaviour
{
    [Header("Dimensiones de la Pista (Chata)")]
    public float roadWidth = 18f;
    public float curbWidth = 1.4f;
    public float roadHeight = 0.02f;
    public float curbHeight = 0.06f;
    public float skirtBottomY = -0.25f;

    [Header("Muros de Contención Exteriores")]
    public bool generateBarriers = true;
    public float barrierMargin = 2.6f;
    public float barrierWidth = 0.55f;
    public float barrierHeight = 1.15f;

    [Header("Suavizado y Texturas")]
    [Range(80, 600)]
    public int resolution = 360;
    public float asphaltTileLength = 10f;
    public float curbTileLength = 5f;

    [Header("Materiales")]
    public Material asphaltMaterial;
    public Material curbMaterial;
    public Material barrierMaterial;

    private SplineContainer splineContainer;
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private MeshCollider meshCollider;
    private Mesh generatedMesh;

    void OnEnable()
    {
        CacheComponents();
        Spline.Changed += OnSplineChanged;
        RebuildTrack();
    }

    void OnDisable()
    {
        Spline.Changed -= OnSplineChanged;
    }

    void OnValidate()
    {
        CacheComponents();
        RebuildTrack();
    }

    void OnDestroy()
    {
        if (generatedMesh != null)
        {
            if (Application.isPlaying)
                Destroy(generatedMesh);
            else
                DestroyImmediate(generatedMesh);
        }
    }

    private void OnSplineChanged(Spline spline, int knotIndex, SplineModification modification)
    {
        if (splineContainer != null && splineContainer.Spline == spline)
        {
            RebuildTrack();
        }
    }

    private void CacheComponents()
    {
        if (splineContainer == null) splineContainer = GetComponent<SplineContainer>();
        if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
        if (meshCollider == null) meshCollider = GetComponent<MeshCollider>();
    }

    [ContextMenu("Reconstruir Pista")]
    public void RebuildTrack()
    {
        CacheComponents();
        if (splineContainer == null || splineContainer.Spline == null || splineContainer.Spline.Count < 3)
            return;

        Spline spline = splineContainer.Spline;
        int count = Mathf.Max(60, resolution);
        bool closed = spline.Closed;
        int ringCount = closed ? count + 1 : count;

        Vector3[] centers = new Vector3[ringCount];
        Vector3[] rights = new Vector3[ringCount];
        float[] distances = new float[ringCount];

        // 1. Muestrear puntos completamente planos (Y = 0) en espacio local
        for (int i = 0; i < ringCount; i++)
        {
            float t = closed ? (float)(i % count) / count : (float)i / (ringCount - 1);
            spline.Evaluate(t, out float3 pos, out float3 tan, out float3 _);

            Vector3 p = new Vector3(pos.x, 0f, pos.z);
            Vector3 fwd = new Vector3(tan.x, 0f, tan.z);
            if (fwd.sqrMagnitude < 1e-6f)
                fwd = Vector3.forward;
            else
                fwd.Normalize();

            centers[i] = p;
            rights[i] = Vector3.Cross(Vector3.up, fwd).normalized;

            if (i > 0)
                distances[i] = distances[i - 1] + Vector3.Distance(centers[i - 1], centers[i]);
        }

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();

        var roadTris = new List<int>();
        var curbTris = new List<int>();
        var barrierTris = new List<int>();

        float halfRoad = roadWidth * 0.5f;

        // 2. Submesh 0: Asfalto principal plano
        AddRibbon(verts, normals, uvs, roadTris, centers, rights, distances,
            -halfRoad, roadHeight, halfRoad, roadHeight,
            Vector3.up, asphaltTileLength);

        // 3. Submesh 1: Pianos rojo y blanco en ambos bordes + faldón hacia el pasto
        // Borde izquierdo (superior)
        AddRibbon(verts, normals, uvs, curbTris, centers, rights, distances,
            -(halfRoad + curbWidth), curbHeight, -halfRoad, roadHeight,
            Vector3.up, curbTileLength);
        // Faldón izquierdo al terreno
        AddRibbon(verts, normals, uvs, curbTris, centers, rights, distances,
            -(halfRoad + curbWidth + 0.35f), skirtBottomY, -(halfRoad + curbWidth), curbHeight,
            Vector3.up, curbTileLength);

        // Borde derecho (superior)
        AddRibbon(verts, normals, uvs, curbTris, centers, rights, distances,
            halfRoad, roadHeight, halfRoad + curbWidth, curbHeight,
            Vector3.up, curbTileLength);
        // Faldón derecho al terreno
        AddRibbon(verts, normals, uvs, curbTris, centers, rights, distances,
            halfRoad + curbWidth, curbHeight, halfRoad + curbWidth + 0.35f, skirtBottomY,
            Vector3.up, curbTileLength);

        // 4. Submesh 2: Muros de contención suaves por fuera de la zona de escape
        if (generateBarriers)
        {
            float innerDist = halfRoad + curbWidth + barrierMargin;
            float outerDist = innerDist + barrierWidth;
            float baseY = skirtBottomY;
            float topY = barrierHeight;

            // Muro izquierdo
            AddWallBox(verts, normals, uvs, barrierTris, centers, rights, distances,
                -outerDist, -innerDist, baseY, topY, 6f);

            // Muro derecho
            AddWallBox(verts, normals, uvs, barrierTris, centers, rights, distances,
                innerDist, outerDist, baseY, topY, 6f);
        }

        if (generatedMesh == null)
        {
            generatedMesh = new Mesh { name = "PistaCarrera_Mesh" };
            generatedMesh.hideFlags = HideFlags.DontSave;
        }
        else
        {
            generatedMesh.Clear();
        }

        generatedMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        generatedMesh.SetVertices(verts);
        generatedMesh.SetNormals(normals);
        generatedMesh.SetUVs(0, uvs);
        generatedMesh.subMeshCount = generateBarriers ? 3 : 2;
        generatedMesh.SetTriangles(roadTris, 0);
        generatedMesh.SetTriangles(curbTris, 1);
        if (generateBarriers)
            generatedMesh.SetTriangles(barrierTris, 2);

        generatedMesh.RecalculateBounds();

        meshFilter.sharedMesh = generatedMesh;

        // Asignar materiales si están configurados
        if (generateBarriers)
        {
            Material[] mats = meshRenderer.sharedMaterials;
            if (mats == null || mats.Length != 3 ||
                (asphaltMaterial != null && mats[0] != asphaltMaterial) ||
                (curbMaterial != null && mats[1] != curbMaterial) ||
                (barrierMaterial != null && mats[2] != barrierMaterial))
            {
                meshRenderer.sharedMaterials = new[] { asphaltMaterial, curbMaterial, barrierMaterial };
            }
        }
        else
        {
            meshRenderer.sharedMaterials = new[] { asphaltMaterial, curbMaterial };
        }

        // Actualizar MeshCollider limpio
        meshCollider.sharedMesh = null;
        meshCollider.sharedMesh = generatedMesh;
    }

    private static void AddRibbon(
        List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
        Vector3[] centers, Vector3[] rights, float[] distances,
        float leftOffset, float leftY, float rightOffset, float rightY,
        Vector3 fixedNormal, float vTileLength)
    {
        int startIndex = verts.Count;
        int n = centers.Length;
        float invTile = 1f / Mathf.Max(0.1f, vTileLength);

        for (int i = 0; i < n; i++)
        {
            Vector3 pL = centers[i] + rights[i] * leftOffset;
            pL.y = leftY;
            Vector3 pR = centers[i] + rights[i] * rightOffset;
            pR.y = rightY;

            verts.Add(pL);
            verts.Add(pR);

            normals.Add(fixedNormal);
            normals.Add(fixedNormal);

            float v = distances[i] * invTile;
            uvs.Add(new Vector2(0f, v));
            uvs.Add(new Vector2(1f, v));
        }

        for (int i = 0; i < n - 1; i++)
        {
            int i0 = startIndex + i * 2;
            int i1 = i0 + 1;
            int i2 = i0 + 2;
            int i3 = i0 + 3;

            // Winding hacia arriba (+Y)
            tris.Add(i0);
            tris.Add(i2);
            tris.Add(i1);

            tris.Add(i1);
            tris.Add(i2);
            tris.Add(i3);
        }
    }

    private static void AddWallBox(
        List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
        Vector3[] centers, Vector3[] rights, float[] distances,
        float minOffset, float maxOffset, float bottomY, float topY, float vTileLength)
    {
        // Cara superior
        AddRibbon(verts, normals, uvs, tris, centers, rights, distances,
            minOffset, topY, maxOffset, topY, Vector3.up, vTileLength);

        // Cara lateral izquierda (mira hacia -right)
        AddSideWall(verts, normals, uvs, tris, centers, rights, distances,
            minOffset, bottomY, topY, -1f, vTileLength);

        // Cara lateral derecha (mira hacia +right)
        AddSideWall(verts, normals, uvs, tris, centers, rights, distances,
            maxOffset, bottomY, topY, 1f, vTileLength);
    }

    private static void AddSideWall(
        List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
        Vector3[] centers, Vector3[] rights, float[] distances,
        float offset, float bottomY, float topY, float normalSign, float vTileLength)
    {
        int startIndex = verts.Count;
        int n = centers.Length;
        float invTile = 1f / Mathf.Max(0.1f, vTileLength);

        for (int i = 0; i < n; i++)
        {
            Vector3 pBot = centers[i] + rights[i] * offset;
            pBot.y = bottomY;
            Vector3 pTop = centers[i] + rights[i] * offset;
            pTop.y = topY;

            Vector3 norm = rights[i] * normalSign;
            verts.Add(pBot);
            verts.Add(pTop);
            normals.Add(norm);
            normals.Add(norm);

            float v = distances[i] * invTile;
            uvs.Add(new Vector2(0f, v));
            uvs.Add(new Vector2(1f, v));
        }

        for (int i = 0; i < n - 1; i++)
        {
            int i0 = startIndex + i * 2;
            int i1 = i0 + 1;
            int i2 = i0 + 2;
            int i3 = i0 + 3;

            if (normalSign > 0f)
            {
                tris.Add(i0);
                tris.Add(i1);
                tris.Add(i2);

                tris.Add(i1);
                tris.Add(i3);
                tris.Add(i2);
            }
            else
            {
                tris.Add(i0);
                tris.Add(i2);
                tris.Add(i1);

                tris.Add(i1);
                tris.Add(i2);
                tris.Add(i3);
            }
        }
    }
}
