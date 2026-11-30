using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Indicador de bateria como barra horizontal con texto. Lo usan el HUD del multijugador (MatchHUD, con TMP) y el
// single player (GunSingle, con el Text de UnityEngine.UI que ya tenia ammoText). Quien lo llame le pasa los datos:
//   barra.Actualizar(porcentaje, reserva);
// La barra se llena segun el porcentaje y cambia de color: verde > 50%, naranja entre 10% y 50%, rojo neon <= 10%
// (en ese tramo, mientras quede algo de carga, parpadea, igual que la luz de la pistola).
// El relleno cambia su ancla derecha (no usa Image.Filled porque eso necesita un sprite).
public class BarraBateria : MonoBehaviour
{
    [Header("Referencias (las asigna el menu 18)")]
    public RectTransform relleno;      // hijo que ocupa todo el interior; se recorta por la derecha
    public Image imagenRelleno;
    public TMP_Text texto;             // opcional (multijugador)
    public Text textoUI;               // opcional (single player: el antiguo ammoText)

    [Header("Texto")]
    public string etiquetaReserva = "RESERVA";
    public int reservaMaxima = 0;      // > 0 muestra "RESERVA 2/3"; 0 solo "RESERVA 2"

    [Header("Colores (paleta DarkShot)")]
    public Color colorAlto = new Color(0f, 0.973f, 0.22f, 1f);          // #00F838 verde bateria
    public Color colorMedio = new Color(1f, 0.69f, 0f, 1f);             // #FFB000 naranja
    public Color colorBajo = new Color(0.973f, 0f, 0f, 1f);             // #F80000 rojo neon
    public int umbralMedio = 50;
    public int umbralBajo = 10;
    public float segundosParpadeo = 0.12f;

    float porcentaje = 100f;
    float proximoParpadeo;
    bool apagado;

    // porcentaje: 0-100 (se recorta); reserva: pilas de repuesto
    public void Actualizar(float pct, int reserva)
    {
        porcentaje = Mathf.Clamp(pct, 0f, 100f);

        if (relleno != null)
        {
            Vector2 max = relleno.anchorMax;
            max.x = porcentaje / 100f;
            if (relleno.anchorMax != max) relleno.anchorMax = max;
        }

        string t = "BATERIA " + Mathf.RoundToInt(porcentaje) + "%   " + etiquetaReserva + " " + reserva;
        if (reservaMaxima > 0) t += "/" + reservaMaxima;
        if (texto != null && texto.text != t) texto.text = t;
        if (textoUI != null && textoUI.text != t) textoUI.text = t;

        AplicarColor();
    }

    void OnEnable()
    {
        apagado = false;
        AplicarColor();
    }

    void Update()
    {
        // Parpadeo irregular mientras quede carga pero muy poca (0 < % <= umbralBajo)
        bool parpadea = porcentaje > 0f && porcentaje <= umbralBajo;
        if (!parpadea)
        {
            if (apagado)
            {
                apagado = false;
                AplicarColor();
            }
            return;
        }

        if (Time.unscaledTime < proximoParpadeo) return;
        proximoParpadeo = Time.unscaledTime + segundosParpadeo * Random.Range(0.6f, 1.6f);
        apagado = !apagado;
        AplicarColor();
    }

    void AplicarColor()
    {
        if (imagenRelleno == null) return;
        Color c = porcentaje <= umbralBajo ? colorBajo : (porcentaje <= umbralMedio ? colorMedio : colorAlto);
        if (apagado) c.a = 0.15f;
        imagenRelleno.color = c;
    }
}
