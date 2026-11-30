using UnityEngine;
using UnityEngine.UI;

public class GunSingle : MonoBehaviour
{
    public OVRInput.RawButton shootButton;

    [Header("Light Settings")]
    public Light gunLight;

    [Header("Gun Settings")]
    public float range = 100f; // Alcance del disparo
    public int damage = 1; // Dano que inflige el disparo
    public int ammoCapacity = 20; // Capacidad de municion
    public int batteries = 1; // Cantidad de baterias para recargar
    public AudioSource gunSound; // Sonido del disparo

    [Header("References")]
    public Transform firePoint;
    public LineRenderer linePrefab;

    [Header("Visuals")]
    public float lineDuration = 0.05f;
    public Text ammoText; // Texto con la bateria y las pilas ("BATERIA 85%   PILAS 3"); lo escribe la barra si existe
    public BarraBateria barra; // Barra de bateria (la crea el menu DarkShot/18); si queda vacia se busca en la escena

    [Header("Bateria / Vibracion")]
    public int ammoMaxima = 20; // 100% de bateria (cada disparo gasta 1 = 5%)
    public float vibracionDisparo = 0.05f; // Igual que el multijugador (Gun.vibracionDisparo)

    private void Start()
    {
        gunLight = GetComponent<Light>();
        ActualizarHud();
    }

    void Update()
    {
        if (OVRInput.GetDown(shootButton))
        {
            if (ammoCapacity > 0)
            {
                Shoot();
            }
        }
        if (OVRInput.GetDown(OVRInput.RawButton.B))
        {
            if (batteries > 0)
            {
                reloadGun();
            }
        }
    }

    void Shoot()
    {
        gunSound.pitch = Random.Range(0.7f, 1.5f);
        gunSound.PlayOneShot(gunSound.clip, 0.7f);
        Ray ray = new Ray(firePoint.position, firePoint.forward);
        RaycastHit hit;

        Vector3 endPoint = firePoint.position + firePoint.forward * range;
        bool hayImpacto = false;
        Vector3 normalImpacto = Vector3.up;

        if (Physics.Raycast(ray, out hit, range))
        {
            endPoint = hit.point;
            hayImpacto = true;
            normalImpacto = hit.normal;

            // Damage (optional)
            Health target = hit.collider.GetComponent<Health>();
            if (target != null)
            {
                target.TakeDamage(damage);
            }
        }

        // Instantiate LineRenderer
        LineRenderer line = Instantiate(linePrefab);
        line.SetPosition(0, firePoint.position);
        line.SetPosition(1, endPoint);

        Destroy(line.gameObject, lineDuration);

        // Particulas: destello en la boca del arma y chispas donde pega (si no pega, solo destello)
        EfectosLaser.Destello(firePoint.position, firePoint.forward);
        if (hayImpacto) EfectosLaser.Impacto(endPoint, normalImpacto);

        // Vibracion corta en el control derecho (igual que el multijugador)
        VibracionVR.Pulso(OVRInput.Controller.RTouch, vibracionDisparo);

        ammoCapacity--;
        gunLight.intensity -= 1.9f;
        gunLight.range -= 0.5f;
        ActualizarHud();
    }

    void reloadGun()
    {
        ammoCapacity = ammoMaxima;
        batteries--;
        gunLight.intensity = 40;
        gunLight.range = 15;
        ActualizarHud();
    }

    // Refresca la barra y el texto de bateria. Se llama al disparar, recargar, recoger una pila (BatteryStationSingle)
    // y al morir (PlayerHealthSolo.death).
    public void ActualizarHud()
    {
        if (barra == null) barra = FindFirstObjectByType<BarraBateria>();
        float pct = ammoMaxima > 0 ? 100f * ammoCapacity / ammoMaxima : 0f;

        if (barra != null)
        {
            barra.Actualizar(pct, batteries); // la barra escribe el texto (ammoText esta conectado a ella)
        }
        else if (ammoText != null)
        {
            ammoText.text = "BATERIA " + Mathf.RoundToInt(Mathf.Clamp(pct, 0f, 100f)) + "%   PILAS " + batteries;
        }
    }
}
