using System.Collections.Generic;
using UnityEngine;

// Efectos de particulas del laser: destello en la boca del arma e impacto (chispas) donde pega el rayo.
// Los prefabs FX_Destello y FX_Impacto (Assets/DarkShot/Resources/FX/) los genera el menu DarkShot/18.
// Se usa un pool pequeno por tipo: las instancias se reutilizan y el sistema raiz se desactiva solo al terminar
// (stopAction = Disable), asi que no se crean ni destruyen objetos mientras se juega.
// Si falta el prefab (menu 18 sin correr) no pasa nada: simplemente no hay efecto.
public static class EfectosLaser
{
    const string RutaDestello = "FX/FX_Destello";
    const string RutaImpacto = "FX/FX_Impacto";
    const int TamanoPool = 8;

    class Pool
    {
        public string ruta;
        public GameObject prefab;
        public bool intentoCarga;
        public readonly List<GameObject> items = new List<GameObject>();
        public int siguiente;
    }

    static readonly Pool poolDestello = new Pool { ruta = RutaDestello };
    static readonly Pool poolImpacto = new Pool { ruta = RutaImpacto };
    static Transform contenedor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reiniciar()
    {
        // Con "Enter Play Mode sin recargar dominio" los estaticos sobreviven: se limpian aqui
        contenedor = null;
        poolDestello.items.Clear(); poolDestello.siguiente = 0; poolDestello.intentoCarga = false; poolDestello.prefab = null;
        poolImpacto.items.Clear(); poolImpacto.siguiente = 0; poolImpacto.intentoCarga = false; poolImpacto.prefab = null;
    }

    // Destello en la boca del arma, mirando hacia donde sale el laser
    public static void Destello(Vector3 pos, Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
        Reproducir(poolDestello, pos, Quaternion.LookRotation(dir.normalized));
    }

    // Chispas en el punto de impacto, saliendo en la direccion de la normal de la superficie
    public static void Impacto(Vector3 pos, Vector3 normal)
    {
        if (normal.sqrMagnitude < 0.0001f) normal = Vector3.up;
        normal.Normalize();
        // Un poco separado de la superficie para que no se corte con la geometria
        Reproducir(poolImpacto, pos + normal * 0.01f, Quaternion.LookRotation(normal));
    }

    static void Reproducir(Pool pool, Vector3 pos, Quaternion rot)
    {
        if (!pool.intentoCarga)
        {
            pool.intentoCarga = true;
            pool.prefab = Resources.Load<GameObject>(pool.ruta);
            if (pool.prefab == null) Debug.LogWarning("[EfectosLaser] No se encontro Resources/" + pool.ruta + " (corre el menu DarkShot/18).");
        }
        if (pool.prefab == null) return;

        GameObject go = Obtener(pool);
        if (go == null) return;

        go.transform.SetPositionAndRotation(pos, rot);
        go.SetActive(true);
        ParticleSystem[] sistemas = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < sistemas.Length; i++)
        {
            sistemas[i].Clear(false);
            sistemas[i].Play(false);
        }
    }

    // Una instancia libre (desactivada); si todas estan en uso se recicla la mas antigua
    static GameObject Obtener(Pool pool)
    {
        if (contenedor == null)
        {
            GameObject c = new GameObject("EfectosLaser_Pool");
            Object.DontDestroyOnLoad(c);
            contenedor = c.transform;
        }

        for (int i = pool.items.Count - 1; i >= 0; i--)
        {
            if (pool.items[i] == null) pool.items.RemoveAt(i); // destruida por un cambio de escena
        }

        for (int i = 0; i < pool.items.Count; i++)
        {
            if (!pool.items[i].activeSelf) return pool.items[i];
        }

        if (pool.items.Count < TamanoPool)
        {
            GameObject nuevo = Object.Instantiate(pool.prefab, contenedor);
            nuevo.name = pool.prefab.name;
            nuevo.SetActive(false);
            pool.items.Add(nuevo);
            return nuevo;
        }

        pool.siguiente = (pool.siguiente + 1) % pool.items.Count;
        return pool.items[pool.siguiente];
    }
}
