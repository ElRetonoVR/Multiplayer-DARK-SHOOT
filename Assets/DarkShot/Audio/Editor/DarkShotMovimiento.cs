using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// MENU 20: iguala el movimiento con joystick en todas las escenas (Lobby, SampleScene, ArenaCoop y Arena).
//   - Toma como referencia el rig del jugador de ArenaCoop (el del Cooperativo).
//   - En las demas escenas copia, dentro del rig "[BuildingBlock] Camera Rig":
//       * si estan prendidos o apagados los objetos de locomocion (Locomotor, teletransporte, giro, deslizamiento, pasos),
//       * los valores (numeros, casillas, curvas) de los componentes de locomocion del SDK de Meta
//         (namespace Oculus.Interaction.Locomotion) y si estan activados.
//     No copia referencias a objetos (cada escena conserva las suyas).
//   - Escribe un informe con todas las diferencias en Backups/movimiento_<fecha>.txt y respalda cada escena antes de cambiarla.
// Se puede correr de nuevo.
public static class DarkShotMovimiento
{
    const string RutaReferencia = "Assets/Scenes/ArenaCoop.unity";
    static readonly string[] RutasDestino =
    {
        "Assets/Scenes/Arena.unity",
        "Assets/Scenes/SampleScene.unity",
        "Assets/Scenes/Lobby.unity",
    };

    static readonly string[] PalabrasLocomocion = { "locomot", "teleport", "turn", "slide", "step", "snap" };

    class Valor
    {
        public SerializedPropertyType tipo;
        public object dato;
    }

    class Componente
    {
        public bool habilitado;
        public Dictionary<string, Valor> valores = new Dictionary<string, Valor>();
    }

    class Rig
    {
        public Dictionary<string, bool> activos = new Dictionary<string, bool>();      // ruta -> activeSelf (todos los objetos)
        public Dictionary<string, Componente> componentes = new Dictionary<string, Componente>(); // ruta|Tipo#n -> valores
    }

    [MenuItem("DarkShot/20. Igualar movimiento en todas las escenas")]
    public static void Ejecutar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("DarkShot", "Sal del modo Play antes de ejecutar este paso.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string escenaInicial = EditorSceneManager.GetActiveScene().path;
        StringBuilder informe = new StringBuilder();
        List<string> resumen = new List<string>();
        try
        {
            if (!File.Exists(Abs(RutaReferencia))) throw new System.Exception("No existe " + RutaReferencia + " (corre el menu 10).");

            var escRef = EditorSceneManager.OpenScene(RutaReferencia, OpenSceneMode.Single);
            GameObject raizRef = BuscarRig(escRef);
            if (raizRef == null) throw new System.Exception("No se encontro el rig del jugador en " + RutaReferencia);
            Rig referencia = Leer(raizRef);
            informe.AppendLine("Referencia: " + RutaReferencia + " (" + raizRef.name + "), "
                + referencia.componentes.Count + " componentes de locomocion");
            foreach (var kv in referencia.componentes)
                informe.AppendLine("   " + kv.Key + (kv.Value.habilitado ? "" : "  [desactivado]"));

            foreach (string ruta in RutasDestino)
            {
                if (!File.Exists(Abs(ruta))) { resumen.Add(ruta + ": no existe"); continue; }
                informe.AppendLine();
                informe.AppendLine("== " + ruta);

                var esc = EditorSceneManager.OpenScene(ruta, OpenSceneMode.Single);
                GameObject raiz = BuscarRig(esc);
                if (raiz == null) { informe.AppendLine("   sin rig del jugador"); resumen.Add(ruta + ": sin rig"); continue; }

                int objetos = 0, comps = 0, valores = 0;
                string copia = null;

                // Objetos prendidos/apagados
                Dictionary<string, Transform> mapa = Mapa(raiz.transform);
                foreach (var kv in referencia.activos)
                {
                    Transform t;
                    if (!mapa.TryGetValue(kv.Key, out t)) continue;
                    if (t.gameObject.activeSelf == kv.Value) continue;
                    bool esLocomocion = EsLocomocion(kv.Key);
                    informe.AppendLine("   objeto " + kv.Key + ": " + (t.gameObject.activeSelf ? "prendido" : "apagado")
                        + " (referencia " + (kv.Value ? "prendido" : "apagado") + ")" + (esLocomocion ? "  -> igualado" : "  (no es de locomocion, se deja)"));
                    if (!esLocomocion) continue;
                    if (copia == null) copia = Respaldar(ruta);
                    Undo.RecordObject(t.gameObject, "Igualar movimiento");
                    t.gameObject.SetActive(kv.Value);
                    objetos++;
                }
                foreach (var kv in mapa)
                    if (!referencia.activos.ContainsKey(kv.Key) && EsLocomocion(kv.Key))
                        informe.AppendLine("   objeto solo en esta escena: " + kv.Key);

                // Componentes de locomocion
                Rig destino = Leer(raiz);
                foreach (var kv in destino.componentes)
                    if (!referencia.componentes.ContainsKey(kv.Key))
                        informe.AppendLine("   componente solo en esta escena: " + kv.Key);
                foreach (var kv in referencia.componentes)
                    if (!destino.componentes.ContainsKey(kv.Key))
                        informe.AppendLine("   falta componente de la referencia: " + kv.Key);

                foreach (MonoBehaviour mb in ComponentesLocomocion(raiz))
                {
                    string clave = Clave(raiz.transform, mb);
                    Componente r;
                    if (!referencia.componentes.TryGetValue(clave, out r)) continue;

                    SerializedObject so = new SerializedObject(mb);
                    int cambios = 0;
                    foreach (var v in r.valores)
                    {
                        SerializedProperty p = so.FindProperty(v.Key);
                        if (p == null || p.propertyType != v.Value.tipo) continue;
                        if (Igual(p, v.Value)) continue;
                        informe.AppendLine("   " + clave + "." + v.Key + ": " + Texto(p) + " -> " + TextoValor(v.Value));
                        Escribir(p, v.Value);
                        cambios++;
                    }
                    if (mb.enabled != r.habilitado)
                    {
                        informe.AppendLine("   " + clave + ": " + (mb.enabled ? "activado" : "desactivado") + " -> " + (r.habilitado ? "activado" : "desactivado"));
                    }
                    if (cambios > 0 || mb.enabled != r.habilitado)
                    {
                        if (copia == null) copia = Respaldar(ruta);
                        so.ApplyModifiedPropertiesWithoutUndo();
                        mb.enabled = r.habilitado;
                        EditorUtility.SetDirty(mb);
                        comps++;
                        valores += cambios;
                    }
                }

                if (copia != null)
                {
                    EditorSceneManager.MarkSceneDirty(esc);
                    if (!EditorSceneManager.SaveScene(esc)) throw new System.Exception("No se pudo guardar " + ruta);
                    informe.AppendLine("   copia de seguridad: " + copia);
                }
                resumen.Add(Path.GetFileNameWithoutExtension(ruta) + ": " + objetos + " objetos, " + comps + " componentes, " + valores + " valores igualados");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("[DarkShot] Error en el paso 20: " + e);
            EditorUtility.DisplayDialog("DarkShot", "El paso 20 fallo: " + e.Message + "\n\nRevisa la consola. Hay copias en Backups/.", "OK");
            return;
        }
        finally
        {
            if (!string.IsNullOrEmpty(escenaInicial) && File.Exists(Abs(escenaInicial)))
                EditorSceneManager.OpenScene(escenaInicial, OpenSceneMode.Single);
        }

        string carpeta = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Backups");
        Directory.CreateDirectory(carpeta);
        string archivo = Path.Combine(carpeta, "movimiento_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
        File.WriteAllText(archivo, informe.ToString());

        string texto = "Referencia: ArenaCoop\n- " + string.Join("\n- ", resumen) + "\n\nInforme: " + archivo;
        Debug.Log("[DarkShot] Paso 20\n" + texto + "\n\n" + informe);
        EditorUtility.DisplayDialog("DarkShot - Paso 20", texto, "OK");
    }

    // ------------------------------------------------------------ Lectura
    static GameObject BuscarRig(UnityEngine.SceneManagement.Scene esc)
    {
        foreach (GameObject r in esc.GetRootGameObjects())
            if (r.name == "[BuildingBlock] Camera Rig") return r;
        foreach (GameObject r in esc.GetRootGameObjects())
        {
            OVRCameraRig rig = r.GetComponentInChildren<OVRCameraRig>(true);
            if (rig != null) return rig.transform.root.gameObject;
        }
        return null;
    }

    static Rig Leer(GameObject raiz)
    {
        Rig rig = new Rig();
        foreach (var kv in Mapa(raiz.transform)) rig.activos[kv.Key] = kv.Value.gameObject.activeSelf;
        foreach (MonoBehaviour mb in ComponentesLocomocion(raiz))
        {
            Componente c = new Componente { habilitado = mb.enabled };
            SerializedObject so = new SerializedObject(mb);
            SerializedProperty it = so.GetIterator();
            bool entrar = true;
            while (it.Next(entrar))
            {
                entrar = it.propertyType == SerializedPropertyType.Generic && !it.isArray;
                if (it.propertyPath == "m_Script" || it.propertyPath == "m_Enabled" || it.propertyPath.Contains("Array.size")) continue;
                object dato = Dato(it);
                if (dato != null) c.valores[it.propertyPath] = new Valor { tipo = it.propertyType, dato = dato };
            }
            rig.componentes[Clave(raiz.transform, mb)] = c;
        }
        return rig;
    }

    static List<MonoBehaviour> ComponentesLocomocion(GameObject raiz)
    {
        List<MonoBehaviour> lista = new List<MonoBehaviour>();
        foreach (MonoBehaviour mb in raiz.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            string ns = mb.GetType().Namespace;
            if (ns != null && ns.StartsWith("Oculus.Interaction.Locomotion")) lista.Add(mb);
        }
        return lista;
    }

    static Dictionary<string, Transform> Mapa(Transform raiz)
    {
        Dictionary<string, Transform> mapa = new Dictionary<string, Transform>();
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
        {
            if (t == raiz) continue;
            string ruta = Ruta(raiz, t);
            if (!mapa.ContainsKey(ruta)) mapa[ruta] = t;
        }
        return mapa;
    }

    static string Ruta(Transform raiz, Transform t)
    {
        List<string> partes = new List<string>();
        while (t != null && t != raiz) { partes.Add(t.name); t = t.parent; }
        partes.Reverse();
        return string.Join("/", partes);
    }

    static string Clave(Transform raiz, MonoBehaviour mb)
    {
        MonoBehaviour[] mismos = mb.GetComponents<MonoBehaviour>();
        int n = 0;
        for (int i = 0; i < mismos.Length; i++)
        {
            if (mismos[i] == mb) break;
            if (mismos[i] != null && mismos[i].GetType() == mb.GetType()) n++;
        }
        return Ruta(raiz, mb.transform) + "|" + mb.GetType().Name + "#" + n;
    }

    static bool EsLocomocion(string ruta)
    {
        string r = ruta.ToLowerInvariant();
        for (int i = 0; i < PalabrasLocomocion.Length; i++) if (r.Contains(PalabrasLocomocion[i])) return true;
        return false;
    }

    // ------------------------------------------------------------ Valores
    static object Dato(SerializedProperty p)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer: return p.longValue;
            case SerializedPropertyType.Boolean: return p.boolValue;
            case SerializedPropertyType.Float: return p.doubleValue;
            case SerializedPropertyType.Enum: return p.intValue;
            case SerializedPropertyType.LayerMask: return p.intValue;
            case SerializedPropertyType.Vector2: return p.vector2Value;
            case SerializedPropertyType.Vector3: return p.vector3Value;
            case SerializedPropertyType.Vector4: return p.vector4Value;
            case SerializedPropertyType.Color: return p.colorValue;
            case SerializedPropertyType.AnimationCurve: return p.animationCurveValue;
            default: return null;
        }
    }

    static bool Igual(SerializedProperty p, Valor v)
    {
        object actual = Dato(p);
        if (actual == null) return true;
        if (v.tipo == SerializedPropertyType.AnimationCurve) return CurvasIguales((AnimationCurve)actual, (AnimationCurve)v.dato);
        if (v.tipo == SerializedPropertyType.Float) return System.Math.Abs((double)actual - (double)v.dato) < 1e-6;
        return actual.Equals(v.dato);
    }

    static bool CurvasIguales(AnimationCurve a, AnimationCurve b)
    {
        if (a == null || b == null) return a == b;
        if (a.length != b.length) return false;
        for (int i = 0; i < a.length; i++)
            if (!a[i].Equals(b[i])) return false;
        return true;
    }

    static void Escribir(SerializedProperty p, Valor v)
    {
        switch (v.tipo)
        {
            case SerializedPropertyType.Integer: p.longValue = (long)v.dato; break;
            case SerializedPropertyType.Boolean: p.boolValue = (bool)v.dato; break;
            case SerializedPropertyType.Float: p.doubleValue = (double)v.dato; break;
            case SerializedPropertyType.Enum: p.intValue = (int)v.dato; break;
            case SerializedPropertyType.LayerMask: p.intValue = (int)v.dato; break;
            case SerializedPropertyType.Vector2: p.vector2Value = (Vector2)v.dato; break;
            case SerializedPropertyType.Vector3: p.vector3Value = (Vector3)v.dato; break;
            case SerializedPropertyType.Vector4: p.vector4Value = (Vector4)v.dato; break;
            case SerializedPropertyType.Color: p.colorValue = (Color)v.dato; break;
            case SerializedPropertyType.AnimationCurve: p.animationCurveValue = (AnimationCurve)v.dato; break;
        }
    }

    static string Texto(SerializedProperty p) { object d = Dato(p); return d == null ? "?" : TextoDato(d); }
    static string TextoValor(Valor v) { return TextoDato(v.dato); }
    static string TextoDato(object d)
    {
        AnimationCurve c = d as AnimationCurve;
        if (c != null) return "curva(" + c.length + " claves)";
        return d.ToString();
    }

    // ------------------------------------------------------------ Utilidades
    static string Abs(string rutaAssets) { return Path.Combine(Path.GetDirectoryName(Application.dataPath), rutaAssets); }

    static string Respaldar(string rutaAssets)
    {
        string proyecto = Path.GetDirectoryName(Application.dataPath);
        string carpeta = Path.Combine(proyecto, "Backups");
        Directory.CreateDirectory(carpeta);
        string destino = Path.Combine(carpeta, Path.GetFileNameWithoutExtension(rutaAssets) + "_" +
            System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_movimiento" + Path.GetExtension(rutaAssets));
        File.Copy(Path.Combine(proyecto, rutaAssets), destino, true);
        return destino;
    }
}
