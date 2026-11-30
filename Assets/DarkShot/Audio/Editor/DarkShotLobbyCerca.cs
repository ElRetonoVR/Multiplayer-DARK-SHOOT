using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// MENU 19: acerca al jugador al menu del Lobby.
// El Camera Rig estaba a ~4.9 m del Canvas 'Menu' (y 1.25 m a un lado) y el rayo de seleccion del SDK de Meta
// llega a 5 m: habia que caminar para picar los botones. Este menu pone el rig centrado frente al menu, a
// 'Distancia' metros en horizontal, mirando hacia el, sin cambiar su altura. Respalda la escena en Backups/.
// (El alcance del rayo tambien se sube a 15 m en el juego con AlcanceRayoMenu.cs.)
public static class DarkShotLobbyCerca
{
    const string RutaLobby = "Assets/Scenes/Lobby.unity";
    const float Distancia = 3.5f;

    [MenuItem("DarkShot/19. Acercar el jugador al menu del Lobby")]
    public static void Acercar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("DarkShot", "Sal del modo Play antes de ejecutar este paso.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string copia = Respaldar(RutaLobby);
        Scene escena = EditorSceneManager.OpenScene(RutaLobby, OpenSceneMode.Single);

        GameObject rig = null;
        Canvas menu = null;
        foreach (GameObject g in escena.GetRootGameObjects())
        {
            if (rig == null && g.name == "[BuildingBlock] Camera Rig") rig = g;
            if (menu == null)
            {
                foreach (Canvas c in g.GetComponentsInChildren<Canvas>(true))
                {
                    if (c.name == "Menu") { menu = c; break; }
                }
            }
        }
        if (rig == null) { rig = BuscarRigPorComponente(escena); }
        if (rig == null || menu == null)
        {
            EditorUtility.DisplayDialog("DarkShot", "No se encontro " + (rig == null ? "el Camera Rig" : "el Canvas 'Menu'") + " en el Lobby. No se cambio nada.", "OK");
            return;
        }

        // Centro del menu en el mundo y su "frente" (el lado desde donde se lee: -forward del canvas)
        RectTransform rt = (RectTransform)menu.transform;
        Vector3 centro = rt.TransformPoint(rt.rect.center);
        Vector3 frente = -menu.transform.forward;
        frente.y = 0f;
        if (frente.sqrMagnitude < 0.0001f) frente = Vector3.back;
        frente.Normalize();

        Undo.RecordObject(rig.transform, "Acercar jugador al menu");
        Vector3 antes = rig.transform.position;
        Vector3 nueva = centro + frente * Distancia;
        nueva.y = antes.y; // misma altura
        rig.transform.position = nueva;
        rig.transform.rotation = Quaternion.LookRotation(-frente, Vector3.up);

        EditorSceneManager.MarkSceneDirty(escena);
        bool guardada = EditorSceneManager.SaveScene(escena);

        float distAntes = Vector2.Distance(new Vector2(antes.x, antes.z), new Vector2(centro.x, centro.z));
        string msg = "Copia de seguridad: " + copia + "\n" +
                     "Jugador movido de " + antes.ToString("F2") + " a " + nueva.ToString("F2") + "\n" +
                     "Distancia al menu: " + distAntes.ToString("F1") + " m -> " + Distancia.ToString("F1") + " m, centrado y mirando al menu.\n" +
                     (guardada ? "Escena guardada: " + RutaLobby : "No se pudo guardar el Lobby: guardalo con Ctrl+S.") + "\n\n" +
                     "Ademas, en el juego el rayo de seleccion llega a 15 m (AlcanceRayoMenu.cs).";
        Debug.Log("[DarkShot] Paso 19\n" + msg);
        EditorUtility.DisplayDialog("DarkShot - Paso 19", msg, "OK");
    }

    static GameObject BuscarRigPorComponente(Scene escena)
    {
        foreach (GameObject g in escena.GetRootGameObjects())
        {
            foreach (MonoBehaviour mb in g.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null && mb.GetType().Name == "OVRCameraRig") return mb.gameObject;
            }
        }
        return null;
    }

    static string Respaldar(string rutaAssets)
    {
        string proyecto = Path.GetDirectoryName(Application.dataPath);
        string carpeta = Path.Combine(proyecto, "Backups");
        Directory.CreateDirectory(carpeta);
        string destino = Path.Combine(carpeta, Path.GetFileNameWithoutExtension(rutaAssets) + "_" +
            System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_cerca" + Path.GetExtension(rutaAssets));
        File.Copy(Path.Combine(proyecto, rutaAssets), destino, true);
        return destino;
    }
}
