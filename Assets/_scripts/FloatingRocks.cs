using System.Collections.Generic;
using UnityEngine;

public class FloatingRocks : MonoBehaviour
{
    [Header("Objets à faire flotter et tourner")]
    public List<Transform> objects;

    [Header("Paramètres de flottement")]
    public float floatAmplitude = 0.5f; // hauteur de flottement
    public float floatFrequency = 1f;   // vitesse du mouvement vertical

    [Header("Paramètres de rotation")]
    public Vector3 rotationSpeed = new Vector3(0f, 50f, 0f); // degrés / seconde

    // Positions de base pour garder une oscillation correcte
    private Dictionary<Transform, float> baseHeights = new Dictionary<Transform, float>();

    void Start()
    {
        // Enregistre les positions initiales
        foreach (var obj in objects)
        {
            if (obj != null)
                baseHeights[obj] = obj.position.y;
        }
    }

    void Update()
    {
        float time = Time.time;

        foreach (var obj in objects)
        {
            if (obj == null) continue;

            // Flottement vertical
            float newY = baseHeights[obj] + Mathf.Sin(time * floatFrequency) * floatAmplitude;
            obj.position = new Vector3(obj.position.x, newY, obj.position.z);

            // Rotation
            obj.Rotate(rotationSpeed * Time.deltaTime, Space.Self);
        }
    }
}
