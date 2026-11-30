using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

// Alcance del rayo para picar menus (SDK de Meta, RayInteractor del bloque OVRInteractionComprehensive).
// De fabrica el rayo llega a 5 m y el menu del Lobby queda a ~5 m: habia que caminar hacia el para picarle.
// Al cargar cada escena sube el alcance a 'alcance' metros. Se instala solo (no hay que ponerlo en ninguna escena)
// y usa reflexion por nombre para no depender del ensamblado de Meta.
public static class AlcanceRayoMenu
{
    public static float alcance = 15f;

    const BindingFlags Campos = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
        Aplicar();
    }

    static void AlCargar(Scene escena, LoadSceneMode modo)
    {
        Aplicar();
    }

    public static void Aplicar()
    {
        int n = 0;
        MonoBehaviour[] todos = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < todos.Length; i++)
        {
            MonoBehaviour mb = todos[i];
            if (mb == null || mb.GetType().Name != "RayInteractor") continue;
            if (Poner(mb)) n++;
        }
        if (n > 0) Debug.Log("[AlcanceRayoMenu] Rayo de seleccion a " + alcance + " m en " + n + " interactor(es)");
    }

    static bool Poner(MonoBehaviour mb)
    {
        System.Type t = mb.GetType();
        while (t != null && t != typeof(MonoBehaviour))
        {
            FieldInfo f = t.GetField("_maxRayLength", Campos | BindingFlags.DeclaredOnly);
            if (f != null && f.FieldType == typeof(float))
            {
                if ((float)f.GetValue(mb) < alcance) f.SetValue(mb, alcance);
                return true;
            }
            t = t.BaseType;
        }
        PropertyInfo p = mb.GetType().GetProperty("MaxRayLength", Campos);
        if (p != null && p.CanWrite && p.PropertyType == typeof(float))
        {
            p.SetValue(mb, alcance);
            return true;
        }
        return false;
    }
}
