using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

// Giro con el joystick derecho mas suave (locomocion del SDK de Meta, bloque OVRInteractionComprehensive).
// De fabrica el giro suave tiene una zona muerta de 0.8: no gira nada hasta que el stick pasa del 80% y entonces
// arranca de golpe a ~80 grados/s, lo que se siente "trabado". Aqui, al cargar cada escena:
//   - LocomotionAxisTurnerInteractor: zona muerta 0.2.
//   - TurnerEventBroadcaster (modo Smooth): curva que sube de forma gradual, de 0 grados/s en la zona muerta
//     a 'velocidadMaxima' con el stick al tope (curva cuadratica, sin saltos).
// No necesita estar en ninguna escena: se instala solo. Usa reflexion (por nombre de tipo y de campo) para no
// depender del ensamblado de Meta; si el SDK cambia esos nombres, simplemente no hace nada.
public static class AjusteGiroJoystick
{
    public static float zonaMuerta = 0.2f;
    public static float velocidadMaxima = 110f; // grados por segundo con el stick al tope

    const BindingFlags Campos = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
        Aplicar();
        Reintentar();
    }

    static void AlCargar(Scene escena, LoadSceneMode modo)
    {
        Aplicar();
        Reintentar();
    }

    // El rig de Meta puede terminar de armarse un poco despues de cargar la escena: se aplica otra vez
    static void Reintentar()
    {
        GameObject go = new GameObject("AjusteGiroJoystick");
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<Reaplicar>();
    }

    class Reaplicar : MonoBehaviour
    {
        float t;
        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (t < 1f) return;
            Aplicar();
            Destroy(gameObject);
        }
    }

    public static void Aplicar()
    {
        int zonas = 0, curvas = 0;
        MonoBehaviour[] todos = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < todos.Length; i++)
        {
            MonoBehaviour mb = todos[i];
            if (mb == null) continue;
            string tipo = mb.GetType().Name;
            if (tipo == "LocomotionAxisTurnerInteractor")
            {
                if (PonerFloat(mb, "_deadZone", "DeadZone", zonaMuerta)) zonas++;
            }
            else if (tipo == "TurnerEventBroadcaster")
            {
                if (PonerCurva(mb)) curvas++;
            }
        }
        if (zonas + curvas > 0) Debug.Log("[AjusteGiroJoystick] Giro suave: zona muerta " + zonaMuerta + " en " + zonas + ", curva gradual en " + curvas);
    }

    static bool PonerFloat(MonoBehaviour mb, string campo, string propiedad, float valor)
    {
        FieldInfo f = BuscarCampo(mb.GetType(), campo);
        if (f != null && f.FieldType == typeof(float)) { f.SetValue(mb, valor); return true; }
        PropertyInfo p = mb.GetType().GetProperty(propiedad, Campos);
        if (p != null && p.CanWrite && p.PropertyType == typeof(float)) { p.SetValue(mb, valor); return true; }
        return false;
    }

    static bool PonerCurva(MonoBehaviour mb)
    {
        AnimationCurve curva = CurvaGradual();
        FieldInfo f = BuscarCampo(mb.GetType(), "_smoothTurnCurve");
        if (f != null && f.FieldType == typeof(AnimationCurve)) { f.SetValue(mb, curva); return true; }
        PropertyInfo p = mb.GetType().GetProperty("SmoothTurnCurve", Campos);
        if (p != null && p.CanWrite && p.PropertyType == typeof(AnimationCurve)) { p.SetValue(mb, curva); return true; }
        return false;
    }

    // v(x) = max * ((x - z) / (1 - z))^2 para x >= z; 0 antes. Tangentes exactas para que la curva sea suave.
    static AnimationCurve CurvaGradual()
    {
        float z = Mathf.Clamp(zonaMuerta, 0f, 0.9f);
        float max = velocidadMaxima;
        float k = max / ((1f - z) * (1f - z));
        float xm = (z + 1f) * 0.5f;
        float vm = k * (xm - z) * (xm - z);
        return new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(z, 0f, 0f, 0f),
            new Keyframe(xm, vm, 2f * k * (xm - z), 2f * k * (xm - z)),
            new Keyframe(1f, max, 2f * k * (1f - z), 0f));
    }

    static FieldInfo BuscarCampo(System.Type t, string nombre)
    {
        while (t != null && t != typeof(MonoBehaviour))
        {
            FieldInfo f = t.GetField(nombre, Campos | BindingFlags.DeclaredOnly);
            if (f != null) return f;
            t = t.BaseType;
        }
        return null;
    }
}
