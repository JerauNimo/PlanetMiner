using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PlanetGeneratorV2 : MonoBehaviour
{
    [Header("=== Global Planet Settings ===")]
    public int seed = 0;
    [Range(10f, 1000f)] public float planetRadius = 100f;

    [Header("=== Relief Settings (Layer 1) ===")]
    [Range(0f, 50f)] public float reliefHeight = 5f;
    [Range(0.1f, 10f)] public float reliefDensity = 2f;
    [Range(1, 8)] public int noiseOctaves = 4;
    [Range(0.1f, 1f)] public float noisePersistence = 0.5f;
    [Range(1f, 4f)] public float noiseLacunarity = 2f;

    [Header("=== Mountain Layer (Layer 2) ===")]
    public GameObject[] mountainPrefabs;
    public int mountainCount = 50;
    [Range(0f, 1f)] public float mountainNoiseThreshold = 0.7f;
    public Vector2 mountainScaleRange = new Vector2(0.05f, 0.2f);

    [Header("=== Floating Islands (Layer 3) ===")]
    public GameObject[] islandPrefabs;
    public int islandCount = 20;
    public Vector2 islandAltitudeRange;
    public Vector2 islandScaleRange = new Vector2(0.05f, 0.15f);

    [Header("=== Biome Props (Layer 4) ===")]
    public BiomeProps[] biomes;

    [System.Serializable]
    public class BiomeProps
    {
        public string biomeName;
        public GameObject[] prefabs;
        [Tooltip("Latitude range 0=équateur, 1=pôles")]
        public Vector2 latitudeRange = new Vector2(0f, 1f);
        [Range(0, 1000)] public int propCount = 100;
        public Vector2 scaleRange = new Vector2(0.005f, 0.02f);
    }

    private MeshFilter meshFilter;
    private Mesh mesh;
    private Vector3[] baseVertices;
    private List<GameObject> spawnedObjects = new List<GameObject>();

    void Start()
    {
        GenerateAll();
    }

    [ContextMenu("Generate All")]
    public void GenerateAll()
    {
        ClearChildren();
        GeneratePlanet();
        GenerateMountains();
        GenerateFloatingIslands();
        GenerateBiomeProps();
    }

    // ===============================
    // === COUCHE 1 : PLANÈTE DE BASE
    // ===============================
    [ContextMenu("Generate Planet")]
    public void GeneratePlanet()
    {
        meshFilter = GetComponent<MeshFilter>();
        if (!meshFilter) return;

        mesh = meshFilter.mesh;
        if (!mesh)
        {
            Debug.LogError("❌ Aucun mesh trouvé (mets une primitive Sphere Unity)");
            return;
        }

        if (baseVertices == null || baseVertices.Length != mesh.vertexCount)
            baseVertices = mesh.vertices;

        Vector3[] vertices = new Vector3[baseVertices.Length];
        Random.InitState(seed);

        for (int i = 0; i < baseVertices.Length; i++)
        {
            Vector3 v = baseVertices[i].normalized;
            float noise = GetFractalNoise(v * reliefDensity + Vector3.one * seed);
            vertices[i] = v * (planetRadius + noise * reliefHeight);
        }

        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        Debug.Log($"🌍 Planète générée (radius={planetRadius})");

        MeshCollider collider = gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.providesContacts = true;


    }

    private float GetNoise3D(Vector3 p)
    {
        float xy = Mathf.PerlinNoise(p.x, p.y);
        float yz = Mathf.PerlinNoise(p.y, p.z);
        float zx = Mathf.PerlinNoise(p.z, p.x);
        return (xy + yz + zx) / 3f;
    }

    private float GetFractalNoise(Vector3 p)
    {
        float amplitude = 1f;
        float frequency = 1f;
        float noiseValue = 0f;
        float totalAmplitude = 0f;

        for (int i = 0; i < noiseOctaves; i++)
        {
            noiseValue += GetNoise3D(p * frequency) * amplitude;
            totalAmplitude += amplitude;
            amplitude *= noisePersistence;
            frequency *= noiseLacunarity;
        }

        return noiseValue / totalAmplitude;
    }

    // ===============================
    // === COUCHE 2 : MONTAGNES
    // ===============================
    [ContextMenu("Generate Mountains")]
    public void GenerateMountains()
    {
        if (mountainPrefabs == null || mountainPrefabs.Length == 0) return;
        Random.InitState(seed + 1000);

        for (int i = 0; i < mountainCount; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            float noise = GetFractalNoise(dir * reliefDensity + Vector3.one * seed);
            if (noise < mountainNoiseThreshold) continue;

            GameObject prefab = mountainPrefabs[Random.Range(0, mountainPrefabs.Length)];
            if (prefab == null) continue;

            float localNoise = GetFractalNoise(dir * reliefDensity + Vector3.one * seed);
            float surfaceHeight = planetRadius + localNoise * reliefHeight;
            Vector3 worldPos = transform.position + dir * surfaceHeight;

            GameObject mountain = Instantiate(prefab, worldPos, Quaternion.identity, transform);
            mountain.transform.up = dir;
            mountain.transform.localScale = Vector3.one * planetRadius * Random.Range(mountainScaleRange.x, mountainScaleRange.y);
            spawnedObjects.Add(mountain);
        }

        Debug.Log($"⛰️ Montagnes générées : {mountainCount}");
    }

    // ===============================
    // === COUCHE 3 : ÎLES VOLANTES
    // ===============================
    [ContextMenu("Generate Floating Islands")]
    public void GenerateFloatingIslands()
    {
        if (islandPrefabs == null || islandPrefabs.Length == 0) return;
        Random.InitState(seed + 2000);

        for (int i = 0; i < islandCount; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            Vector3 worldPos = transform.position + dir * planetRadius * Random.Range(islandAltitudeRange.x, islandAltitudeRange.y);
            GameObject prefab = islandPrefabs[Random.Range(0, islandPrefabs.Length)];
            GameObject island = Instantiate(prefab, worldPos, Quaternion.identity, transform);
            island.transform.up = dir;
            island.transform.localScale = Vector3.one * planetRadius * Random.Range(islandScaleRange.x, islandScaleRange.y);
            GetComponent<FloatingRocks>().objects.Add(island.transform);
            spawnedObjects.Add(island);
        }

        Debug.Log($"☁️ Îles volantes générées : {islandCount}");
    }

    // ===============================
    // === COUCHE 4 : PROPS / BIOMES
    // ===============================
    [ContextMenu("Generate Biome Props")]
    public void GenerateBiomeProps()
    {
        Random.InitState(seed + 3000);

        foreach (var biome in biomes)
        {
            if (biome.prefabs == null || biome.prefabs.Length == 0) continue;

            for (int i = 0; i < biome.propCount; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                float latitude = Mathf.Abs(Vector3.Dot(dir, Vector3.up));
                if (latitude < biome.latitudeRange.x || latitude > biome.latitudeRange.y) continue;

                GameObject prefab = biome.prefabs[Random.Range(0, biome.prefabs.Length)];
                if (prefab == null) continue;

                Vector3 worldPos = transform.position + dir * (planetRadius + reliefHeight * 0.5f);
                GameObject prop = Instantiate(prefab, worldPos, Quaternion.identity, transform);
                prop.transform.up = dir;
                prop.transform.RotateAround(worldPos, dir, Random.Range(0f, 360f));
                float scale = planetRadius * Random.Range(biome.scaleRange.x, biome.scaleRange.y);
                prop.transform.localScale = Vector3.one * scale;
                spawnedObjects.Add(prop);
            }
        }

        Debug.Log($"🌿 Props de biomes générés !");
    }

    // ===============================
    // === UTILITAIRES
    // ===============================
    private void ClearChildren()
    {
        foreach (var obj in spawnedObjects)
            if (obj != null) DestroyImmediate(obj);
        spawnedObjects.Clear();
    }

    [ContextMenu("Generate Random Planet")]
    public void GenerateRandomPlanet()
    {
        seed = Random.Range(0, int.MaxValue);
        GenerateAll();
    }
}
