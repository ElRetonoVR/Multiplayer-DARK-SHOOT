using UnityEngine;

// Pasos del Bloom en audio espacial 3D. Mide la velocidad real por desplazamiento del transform (no usa el
// NavMeshAgent), asi funciona igual en el Bloom del single player (pool que se activa y desactiva) y en BloomNet
// (en todos los clientes, porque cada uno ve moverse el transform que sincroniza Photon).
// Crea su propio AudioSource 3D (el Bloom ya tiene otro para la respiracion).
// Los clips (Assets/DarkShot/Audio/Bloom_Step_N.wav) los asigna el menu DarkShot/18.
[DisallowMultipleComponent]
public class PasosBloom : MonoBehaviour
{
    [Header("Clips (se elige uno al azar, sin repetir el anterior)")]
    public AudioClip[] clips;

    [Header("Audio 3D")]
    [Range(0f, 1f)] public float volumen = 0.8f;
    public float distanciaMinima = 1f;
    public float distanciaMaxima = 15f;
    public float pitchMin = 0.85f;
    public float pitchMax = 1.15f;

    [Header("Ritmo")]
    public float velocidadMinima = 0.2f;   // m/s: por debajo no hay pasos
    public float metrosPorPaso = 0.9f;     // intervalo = metrosPorPaso / velocidad
    public float intervaloMin = 0.3f;
    public float intervaloMax = 0.7f;
    public float suavizado = 12f;          // filtro de la velocidad medida (la posicion remota llega a saltos)
    public float saltoMaximo = 3f;         // un desplazamiento mayor en un frame es un teletransporte: se ignora

    AudioSource fuente;
    Vector3 ultimaPos;
    bool hayUltimaPos;
    float velocidad;
    float proximoPaso;
    int ultimoClip = -1;

    void Awake()
    {
        fuente = gameObject.AddComponent<AudioSource>();
        fuente.playOnAwake = false;
        fuente.loop = false;
        fuente.spatialBlend = 1f;
        fuente.rolloffMode = AudioRolloffMode.Logarithmic;
        fuente.minDistance = distanciaMinima;
        fuente.maxDistance = distanciaMaxima;
        fuente.dopplerLevel = 0f;
        fuente.volume = volumen;
    }

    // El Bloom del single vuelve del pool en otro sitio: se olvida la posicion anterior
    void OnEnable()
    {
        hayUltimaPos = false;
        velocidad = 0f;
        proximoPaso = Time.time + Random.Range(0f, 0.3f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 pos = transform.position;
        if (!hayUltimaPos)
        {
            ultimaPos = pos;
            hayUltimaPos = true;
            return;
        }

        Vector3 delta = pos - ultimaPos;
        ultimaPos = pos;
        delta.y = 0f; // solo el plano horizontal
        float d = delta.magnitude;
        if (d > saltoMaximo)
        {
            velocidad = 0f; // teletransporte (Warp, respawn)
            return;
        }

        float instantanea = d / dt;
        velocidad = Mathf.Lerp(velocidad, instantanea, 1f - Mathf.Exp(-suavizado * dt));

        if (velocidad <= velocidadMinima) return;
        if (Time.time < proximoPaso) return;

        float intervalo = Mathf.Clamp(metrosPorPaso / velocidad, intervaloMin, intervaloMax);
        proximoPaso = Time.time + intervalo;
        Sonar();
    }

    void Sonar()
    {
        if (fuente == null || clips == null || clips.Length == 0) return;

        int i = Random.Range(0, clips.Length);
        if (clips.Length > 1 && i == ultimoClip) i = (i + 1) % clips.Length;
        ultimoClip = i;
        if (clips[i] == null) return;

        fuente.pitch = Random.Range(pitchMin, pitchMax);
        fuente.PlayOneShot(clips[i]);
    }
}
