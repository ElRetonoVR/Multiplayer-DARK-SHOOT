using UnityEngine;
using UnityEngine.UI;

public class PlayerHealthSolo : MonoBehaviour
{
    public int maxHealth = 100; // Salud máxima del jugador
    [SerializeField] int currentHealth; // Salud actual del jugador que puede variar
    public float noDamageTimer = 0f; //Tiempo sin haber recibido daño para la regeneración de salud
    public float deathTimer = 0f; //Tiempo desde que el jugador "murió" para permitirle escapar o recuperarse antes de volver a la normalidad
    public bool isDead = false; // Muerto o vivo
    public float regeneracionPorSegundo = 20f; // Salud que recupera por segundo (independiente de los FPS)
    private float regeneracionAcumulada = 0f; // Fracciones de salud acumuladas entre frames
    public Text textScore; // Puntaje que se muestra en pantalla
    ScoreSingle scoreSingle; // Referencia al componente ScoreSingle para actualizar el puntaje al morir
    public float segundosPerdidosAlMorir = 8f; // GDD: morir quita 8 segundos del tiempo
    public JumpscareBloom jumpscare; // Susto del Bloom al alcanzar al jugador (opcional, si queda vacio se busca en la escena)
    TimerScript timerScript; // Referencia al temporizador para restar tiempo al morir
    public float vibracionImpacto = 0.2f; // Segundos de vibracion al recibir un golpe

    void Start()
    {
        currentHealth = maxHealth;
        scoreSingle = FindAnyObjectByType<ScoreSingle>(); //Busca el componente ScoreSingle en la escena para actualizar el puntaje y no tener que arrastrarlo manualmente al inspector
        timerScript = FindAnyObjectByType<TimerScript>();
        if (jumpscare == null)
        {
            jumpscare = FindAnyObjectByType<JumpscareBloom>();
        }
    }
    void Update()
    {
        noDamageTimer += Time.deltaTime;
        textScore.text = "Score: " + scoreSingle.GetScore();
        if (noDamageTimer > 8 && currentHealth < maxHealth) //Si han pasado más de 8 segundos sin recibir daño y la salud actual es menor que la salud máxima, regenera salud hasta el tope
        {
            regeneracionAcumulada += regeneracionPorSegundo * Time.deltaTime;
            int puntos = Mathf.FloorToInt(regeneracionAcumulada);
            if (puntos > 0)
            {
                currentHealth = Mathf.Min(currentHealth + puntos, maxHealth);
                regeneracionAcumulada -= puntos;
            }
        }
        if (isDead) //Registra la muerte del jugador, le quita puntaje y le da la oportunidad de escapar o pelear por 5 segundos
        {
            deathTimer += Time.deltaTime; // Si han pasado más de X segundos desde la muerte, el jugador vuelve a la normalidad
            if (deathTimer >= 5f)
            {
                isDead = false;
                deathTimer = 0f;
            }
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Enemy"))
        {
            if (!isDead && jumpscare != null)
            {
                jumpscare.Activar(); // El Bloom alcanzo al jugador
            }
            TakeDamage(20); // Cada enemigo causa 20 puntos de daño
        }
    }

    public void TakeDamage(int damage)
    {
        if (isDead) return; // Evita recibir daño mientras está "muerto" para permitir al jugador escapar o recuperarse

        currentHealth -= damage;
        noDamageTimer = 0f;

        // Vibracion en ambos controles al recibir un golpe (mismos valores que PlayerHealth del multijugador)
        VibracionVR.Pulso(OVRInput.Controller.LTouch, vibracionImpacto, 0.8f);
        VibracionVR.Pulso(OVRInput.Controller.RTouch, vibracionImpacto, 0.8f);
        regeneracionAcumulada = 0f;

        if (currentHealth <= 0)
        {
            death();
        }
    }

    public void death()
    {
        currentHealth = maxHealth;
        GunSingle gun = FindAnyObjectByType<GunSingle>();
        gun.gunLight.intensity = 40f;
        gun.gunLight.range = 15f;
        gun.ammoCapacity = gun.ammoMaxima;
        gun.ActualizarHud(); // la bateria vuelve al 100%: se refleja en la barra y el texto
        isDead = true;
        scoreSingle.downScore();
        if (timerScript != null)
        {
            timerScript.timer = Mathf.Max(timerScript.timer - segundosPerdidosAlMorir, 0f);
        }
    }
}
