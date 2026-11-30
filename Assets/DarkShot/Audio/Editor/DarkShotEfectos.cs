using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// MENU 18: efectos del laser, pasos de los Blooms y barra de bateria.
//   1. Material URP de particulas (Particles/Unlit, aditivo) + textura de punto suave + prefabs FX_Destello y FX_Impacto
//      en Assets/DarkShot/Resources/FX/ (los carga EfectosLaser con Resources.Load).
//   2. Importacion de los WAV Bloom_Step_N (mono, Decompress On Load).
//   3. PasosBloom en Bloom_Base/LabCoat/Engineer (Assets/DarkShot/Prefabs) y BloomNet_* (Photon/.../Resources).
//   4. Barra de bateria (BarraBateria) en el HUD de SampleScene y ArenaCoop (MatchHUD) y en el Canvas de Arena (ammoText de GunSingle).
// Es idempotente: se puede correr varias veces sin duplicar nada (los assets se sobrescriben, los objetos de escena se
// reutilizan por nombre). Hace copia de las escenas en Backups/ antes de tocarlas y al final reabre el Lobby.
public static class DarkShotEfectos
{
    // ---------------------------------------------------------------- Rutas
    const string DirFx = "Assets/DarkShot/Resources/FX";
    const string RutaTextura = DirFx + "/FX_Punto.png";
    const string RutaMaterial = DirFx + "/FX_Particulas.mat";
    const string RutaDestello = DirFx + "/FX_Destello.prefab";
    const string RutaImpacto = DirFx + "/FX_Impacto.prefab";
    const string DirAudio = "Assets/DarkShot/Audio";
    const string DirPrefabsBloom = "Assets/DarkShot/Prefabs";
    const string DirResourcesPhoton = "Assets/Photon/PhotonUnityNetworking/Resources";
    const string RutaSample = "Assets/Scenes/SampleScene.unity";
    const string RutaCoop = "Assets/Scenes/ArenaCoop.unity";
    const string RutaArena = "Assets/Scenes/Arena.unity";
    const string RutaLobby = "Assets/Scenes/Lobby.unity";
    const string NombreBarra = "BarraBateria";
    const int MaxPasos = 8;

    static readonly string[] VariantesBloom = { "Base", "LabCoat", "Engineer" };

    // Paleta DarkShot (DARK.pdf)
    static readonly Color Cian = new Color(0.098f, 0.784f, 0.878f, 1f);       // #19C8E0 cian laser brillante
    static readonly Color CianOscuro = new Color(0.063f, 0.627f, 0.722f, 1f);  // #10A0B8
    static readonly Color GrisHumo = new Color(0.110f, 0.110f, 0.110f, 1f);    // #1C1C1C
    static readonly Color Texto = new Color(0.929f, 0.929f, 0.929f, 1f);       // #EDEDED

    // =====================================================================
    //  MENU 18
    // =====================================================================
    [MenuItem("DarkShot/18. Efectos, pasos y barra de bateria")]
    public static void Ejecutar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("DarkShot", "Sal del modo Play antes de ejecutar este paso.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        List<string> hecho = new List<string>();
        List<string> avisos = new List<string>();

        try
        {
            Log("Paso 18: efectos, pasos y barra de bateria...");
            AssetDatabase.Refresh();

            // ---- 1. Particulas
            CrearEfectos(hecho, avisos);

            // ---- 2. WAV de pasos
            ImportarPasos(hecho, avisos);

            // ---- 3. PasosBloom en los prefabs
            PasosEnPrefabs(hecho, avisos);

            // ---- 4. Barra de bateria en las escenas
            BarraEnEscenaHud(RutaSample, hecho, avisos);
            BarraEnEscenaHud(RutaCoop, hecho, avisos);
            BarraEnArena(hecho, avisos);

            AssetDatabase.SaveAssets();
            if (File.Exists(Abs(RutaLobby))) EditorSceneManager.OpenScene(RutaLobby, OpenSceneMode.Single);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[DarkShot] Error en el paso 18: " + e);
            EditorUtility.DisplayDialog("DarkShot", "El paso 18 fallo: " + e.Message + "\n\nRevisa la consola. Hay copias de las escenas en la carpeta Backups/.", "OK");
            return;
        }

        Resumen("Paso 18", hecho, avisos,
            "Prueba: dispara (destello y chispas cian), acercate a un Bloom (pasos 3D) y mira la barra de bateria (verde > 50%, naranja, rojo y parpadeo <= 10%).");
    }

    // =====================================================================
    //  1. Material, textura y prefabs de particulas
    // =====================================================================
    static void CrearEfectos(List<string> hecho, List<string> avisos)
    {
        AsegurarCarpeta(DirFx);

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            avisos.Add("No se encontro el shader 'Universal Render Pipeline/Particles/Unlit' (URP): no se crearon los efectos de particulas.");
            return;
        }

        // Textura de punto suave (blanco con alfa radial) para que las particulas no sean cuadrados
        Texture2D tex = CrearTexturaPunto();

        // Material aditivo (mismas propiedades y keywords que pone el inspector de URP en Surface = Transparent, Blending = Additive)
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(RutaMaterial);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, RutaMaterial);
        }
        else
        {
            mat.shader = shader;
        }
        mat.name = "FX_Particulas";
        SetFloat(mat, "_Surface", 1f);                                 // 0 opaco, 1 transparente
        SetFloat(mat, "_Blend", 2f);                                   // 0 alpha, 1 premultiply, 2 additive, 3 multiply
        SetFloat(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
        SetFloat(mat, "_DstBlend", (float)BlendMode.One);
        SetFloat(mat, "_SrcBlendAlpha", (float)BlendMode.One);
        SetFloat(mat, "_DstBlendAlpha", (float)BlendMode.One);
        SetFloat(mat, "_ZWrite", 0f);
        SetFloat(mat, "_AlphaClip", 0f);
        SetFloat(mat, "_SoftParticlesEnabled", 0f);
        SetFloat(mat, "_CameraFadingEnabled", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHAMODULATE_ON");
        mat.DisableKeyword("_SOFTPARTICLES_ON");
        mat.DisableKeyword("_FADING_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(mat);
        hecho.Add("Material " + RutaMaterial + " (URP Particles/Unlit, aditivo)");

        // Prefabs
        CrearPrefabDestello(mat);
        CrearPrefabImpacto(mat);
        hecho.Add("Prefabs " + RutaDestello + " (7 particulas) y " + RutaImpacto + " (13 particulas): cian laser, sin luces, sombras ni colisiones");
    }

    static void SetFloat(Material m, string nombre, float valor)
    {
        if (m.HasProperty(nombre)) m.SetFloat(nombre, valor);
    }

    static Texture2D CrearTexturaPunto()
    {
        const int n = 32;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; // 0 centro, 1 borde
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);                                         // smoothstep: nucleo brillante, borde suave
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        t.Apply();
        File.WriteAllBytes(Abs(RutaTextura), t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(RutaTextura, ImportAssetOptions.ForceUpdate);

        TextureImporter imp = AssetImporter.GetAtPath(RutaTextura) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 64;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(RutaTextura);
    }

    // Destello en la boca del arma: 6 chispas rapidas hacia delante + 1 flash. Eje +Z = direccion del disparo.
    static void CrearPrefabDestello(Material mat)
    {
        GameObject raiz = new GameObject("FX_Destello");
        try
        {
            ParticleSystem chispas = NuevoSistema(raiz, mat, true);
            Principal(chispas, 0.1f, 0.08f, 0.16f, 1.5f, 4f, 0.012f, 0.028f, 0f, 8, Cian, Color.white, true);
            Rafaga(chispas, 6);
            Cono(chispas, 18f, 0.005f);
            Desvanecer(chispas, true);

            GameObject hijo = new GameObject("Flash");
            hijo.transform.SetParent(raiz.transform, false);
            ParticleSystem flash = NuevoSistema(hijo, mat, false);
            Principal(flash, 0.05f, 0.05f, 0.07f, 0f, 0f, 0.10f, 0.14f, 0f, 2, Cian, Color.white, false);
            Rafaga(flash, 1);
            SinForma(flash);
            Desvanecer(flash, true);

            PrefabUtility.SaveAsPrefabAsset(raiz, RutaDestello);
        }
        finally
        {
            Object.DestroyImmediate(raiz);
        }
    }

    // Impacto: 12 chispas en abanico alrededor de la normal (eje +Z) + 1 flash en el punto
    static void CrearPrefabImpacto(Material mat)
    {
        GameObject raiz = new GameObject("FX_Impacto");
        try
        {
            ParticleSystem chispas = NuevoSistema(raiz, mat, true);
            Principal(chispas, 0.1f, 0.12f, 0.30f, 1.2f, 3.5f, 0.010f, 0.022f, 0.5f, 16, Cian, Color.white, true);
            Rafaga(chispas, 12);
            Cono(chispas, 55f, 0.01f);
            Desvanecer(chispas, true);

            GameObject hijo = new GameObject("Flash");
            hijo.transform.SetParent(raiz.transform, false);
            ParticleSystem flash = NuevoSistema(hijo, mat, false);
            Principal(flash, 0.05f, 0.07f, 0.10f, 0f, 0f, 0.12f, 0.18f, 0f, 2, Cian, Color.white, false);
            Rafaga(flash, 1);
            SinForma(flash);
            Desvanecer(flash, true);

            PrefabUtility.SaveAsPrefabAsset(raiz, RutaImpacto);
        }
        finally
        {
            Object.DestroyImmediate(raiz);
        }
    }

    static ParticleSystem NuevoSistema(GameObject go, Material mat, bool estirado)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // para poder cambiar la duracion

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = estirado ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (estirado)
        {
            r.velocityScale = 0.04f;
            r.lengthScale = 2f;
            r.cameraVelocityScale = 0f;
        }
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        r.allowOcclusionWhenDynamic = false;
        return ps;
    }

    // Modulo principal. Solo el sistema raiz se desactiva al terminar (el flash dura menos que las chispas)
    static void Principal(ParticleSystem ps, float duracion, float vidaMin, float vidaMax, float velMin, float velMax,
        float tamMin, float tamMax, float gravedad, int maxParticulas, Color c1, Color c2, bool desactivarAlTerminar)
    {
        ParticleSystem.MainModule main = ps.main;
        main.duration = duracion;
        main.loop = false;
        main.playOnAwake = false;
        main.startDelay = new ParticleSystem.MinMaxCurve(0f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(vidaMin, vidaMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(velMin, velMax);
        main.startSize = new ParticleSystem.MinMaxCurve(tamMin, tamMax);
        main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
        main.gravityModifier = new ParticleSystem.MinMaxCurve(gravedad);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticulas;
        main.stopAction = desactivarAlTerminar ? ParticleSystemStopAction.Disable : ParticleSystemStopAction.None;
    }

    static void Rafaga(ParticleSystem ps, int cantidad)
    {
        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        em.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
        em.rateOverDistance = new ParticleSystem.MinMaxCurve(0f);
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)cantidad) });
    }

    static void Cono(ParticleSystem ps, float angulo, float radio)
    {
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = angulo;
        sh.radius = radio;
    }

    static void SinForma(ParticleSystem ps)
    {
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.enabled = false;
    }

    // Se apagan (alfa) y se encogen hasta el final de su vida
    static void Desvanecer(ParticleSystem ps, bool encoger)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(g);

        if (encoger)
        {
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
        }
    }

    // =====================================================================
    //  2. WAV de pasos
    // =====================================================================
    static void ImportarPasos(List<string> hecho, List<string> avisos)
    {
        int n = 0;
        for (int i = 1; i <= MaxPasos; i++)
        {
            string ruta = RutaPaso(i);
            if (!File.Exists(Abs(ruta))) continue;

            AudioImporter imp = AssetImporter.GetAtPath(ruta) as AudioImporter;
            if (imp == null)
            {
                AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
                imp = AssetImporter.GetAtPath(ruta) as AudioImporter;
            }
            if (imp == null) continue;

            AudioImporterSampleSettings s = imp.defaultSampleSettings;
            bool cambio = !imp.forceToMono
                || s.loadType != AudioClipLoadType.DecompressOnLoad
                || s.compressionFormat != AudioCompressionFormat.PCM;
            if (cambio)
            {
                imp.forceToMono = true;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
            n++;
        }
        if (n == 0) avisos.Add("No se encontro ningun " + DirAudio + "/Bloom_Step_N.wav: los Blooms no tendran pasos.");
        else hecho.Add("Importacion de " + n + " clips Bloom_Step_N.wav (mono, Decompress On Load, PCM)");
    }

    static string RutaPaso(int i) { return DirAudio + "/Bloom_Step_" + i + ".wav"; }

    static AudioClip[] CargarClipsPasos()
    {
        List<AudioClip> lista = new List<AudioClip>();
        for (int i = 1; i <= MaxPasos; i++)
        {
            AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(RutaPaso(i));
            if (c != null) lista.Add(c);
        }
        return lista.ToArray();
    }

    // =====================================================================
    //  3. PasosBloom en los prefabs
    // =====================================================================
    // Agrega PasosBloom (o solo actualiza sus clips si ya existe). Lo usa tambien el menu 8 al crear BloomNet_*.
    // 'raiz' es el contenido de un prefab (LoadPrefabContents) o un objeto de escena. Devuelve false si no hay clips.
    public static bool AsegurarPasos(GameObject raiz, List<string> avisos)
    {
        AudioClip[] clips = CargarClipsPasos();
        if (clips.Length == 0)
        {
            if (avisos != null) avisos.Add("No se encontraron los clips " + DirAudio + "/Bloom_Step_N.wav: no se agrego PasosBloom a " + raiz.name + " (corre el menu 18).");
            return false;
        }
        PasosBloom p = raiz.GetComponent<PasosBloom>();
        if (p == null) p = raiz.AddComponent<PasosBloom>();
        p.clips = clips;
        EditorUtility.SetDirty(p);
        return true;
    }

    static void PasosEnPrefabs(List<string> hecho, List<string> avisos)
    {
        int ok = 0;
        List<string> rutas = new List<string>();
        for (int i = 0; i < VariantesBloom.Length; i++)
        {
            rutas.Add(DirPrefabsBloom + "/Bloom_" + VariantesBloom[i] + ".prefab");
            rutas.Add(DirResourcesPhoton + "/BloomNet_" + VariantesBloom[i] + ".prefab");
        }

        foreach (string ruta in rutas)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ruta) == null) continue; // los que no existan se saltan
            GameObject raiz = PrefabUtility.LoadPrefabContents(ruta);
            try
            {
                if (AsegurarPasos(raiz, avisos))
                {
                    PrefabUtility.SaveAsPrefabAsset(raiz, ruta);
                    ok++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(raiz);
            }
        }

        if (ok > 0) hecho.Add("PasosBloom (con clips) en " + ok + " prefabs de Bloom (Bloom_* y BloomNet_* que existen)");
        else avisos.Add("No se agrego PasosBloom a ningun prefab (faltan los prefabs Bloom_* / BloomNet_* o los clips).");
    }

    // =====================================================================
    //  4. Barra de bateria
    // =====================================================================
    // Barra del HUD del multijugador (TMP): texto arriba y barra debajo, esquina inferior izquierda (donde estaba el texto de bateria).
    // Idempotente: si ya hay una 'BarraBateria' completa bajo 'padre' la devuelve tal cual.
    public static BarraBateria CrearBarraHud(RectTransform padre, TMP_FontAsset fuente)
    {
        BarraBateria existente = BuscarBarra(padre);
        if (existente != null) return existente;

        BarraBateria barra = ConstruirBarra(padre, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 20f),
            460f, 80f, 30f, 3f, fuente, true);
        barra.etiquetaReserva = "RESERVA";
        barra.reservaMaxima = 3;
        barra.Actualizar(100f, 1);
        EditorUtility.SetDirty(barra);
        return barra;
    }

    static BarraBateria BuscarBarra(Transform padre)
    {
        Transform viejo = padre.Find(NombreBarra);
        if (viejo == null) return null;
        BarraBateria b = viejo.GetComponent<BarraBateria>();
        if (b != null && b.relleno != null && b.imagenRelleno != null) return b;
        Object.DestroyImmediate(viejo.gameObject); // incompleta: se rehace
        return null;
    }

    // Raiz (BarraBateria) con: [Texto TMP opcional arriba] y Borde > Fondo > Relleno abajo.
    static BarraBateria ConstruirBarra(RectTransform padre, Vector2 ancla, Vector2 pivote, Vector2 pos,
        float ancho, float altoTotal, float altoBarra, float borde, TMP_FontAsset fuente, bool conTexto)
    {
        GameObject goRaiz = new GameObject(NombreBarra, typeof(RectTransform));
        goRaiz.layer = padre.gameObject.layer;
        goRaiz.transform.SetParent(padre, false);
        RectTransform rt = goRaiz.GetComponent<RectTransform>();
        rt.anchorMin = ancla;
        rt.anchorMax = ancla;
        rt.pivot = pivote;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(ancho, altoTotal);

        // Borde (abajo, ancho completo)
        RectTransform rBorde = NuevaImagen(rt, "Borde", CianOscuro);
        rBorde.anchorMin = new Vector2(0f, 0f);
        rBorde.anchorMax = new Vector2(1f, 0f);
        rBorde.pivot = new Vector2(0.5f, 0f);
        rBorde.anchoredPosition = Vector2.zero;
        rBorde.sizeDelta = new Vector2(0f, altoBarra);

        // Fondo gris humo, dentro del borde
        RectTransform rFondo = NuevaImagen(rBorde, "Fondo", GrisHumo);
        rFondo.anchorMin = Vector2.zero;
        rFondo.anchorMax = Vector2.one;
        rFondo.offsetMin = new Vector2(borde, borde);
        rFondo.offsetMax = new Vector2(-borde, -borde);

        // Relleno: ocupa todo el fondo y se recorta por la derecha (anchorMax.x = porcentaje)
        RectTransform rRelleno = NuevaImagen(rFondo, "Relleno", new Color(0f, 0.973f, 0.22f, 1f));
        rRelleno.anchorMin = Vector2.zero;
        rRelleno.anchorMax = Vector2.one;
        rRelleno.pivot = new Vector2(0f, 0.5f);
        rRelleno.offsetMin = Vector2.zero;
        rRelleno.offsetMax = Vector2.zero;

        BarraBateria barra = goRaiz.AddComponent<BarraBateria>();
        barra.relleno = rRelleno;
        barra.imagenRelleno = rRelleno.GetComponent<Image>();

        if (conTexto)
        {
            GameObject goTexto = new GameObject("Texto", typeof(RectTransform));
            goTexto.layer = padre.gameObject.layer;
            goTexto.transform.SetParent(rt, false);
            RectTransform rtt = goTexto.GetComponent<RectTransform>();
            rtt.anchorMin = new Vector2(0f, 1f);
            rtt.anchorMax = new Vector2(1f, 1f);
            rtt.pivot = new Vector2(0f, 1f);
            rtt.anchoredPosition = Vector2.zero;
            rtt.sizeDelta = new Vector2(0f, altoTotal - altoBarra);

            TextMeshProUGUI t = goTexto.AddComponent<TextMeshProUGUI>();
            if (fuente != null) t.font = fuente;
            t.fontSize = 32f;
            t.alignment = TextAlignmentOptions.BottomLeft;
            t.color = Texto;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            t.raycastTarget = false;
            t.text = "";
            barra.texto = t;
        }
        return barra;
    }

    static RectTransform NuevaImagen(RectTransform padre, string nombre, Color color)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        go.layer = padre.gameObject.layer;
        go.transform.SetParent(padre, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go.GetComponent<RectTransform>();
    }

    // ---- SampleScene y ArenaCoop: MatchHUD
    static void BarraEnEscenaHud(string rutaEscena, List<string> hecho, List<string> avisos)
    {
        if (!File.Exists(Abs(rutaEscena)))
        {
            avisos.Add("No existe " + rutaEscena + ": se salta su HUD.");
            return;
        }

        hecho.Add("Copia de seguridad: " + Respaldar(rutaEscena));
        UnityEngine.SceneManagement.Scene escena = EditorSceneManager.OpenScene(rutaEscena, OpenSceneMode.Single);
        MatchHUD[] huds = Object.FindObjectsByType<MatchHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (huds.Length == 0)
        {
            avisos.Add("No hay MatchHUD en " + rutaEscena + " (corre el menu 6 / 10 para crear el HUD).");
            return;
        }

        foreach (MatchHUD hud in huds)
        {
            RectTransform rt = hud.GetComponent<RectTransform>();
            if (rt == null) { avisos.Add("MatchHUD sin RectTransform en " + rutaEscena); continue; }

            TMP_FontAsset fuente = hud.textoBateria != null ? hud.textoBateria.font : null;
            BarraBateria barra = CrearBarraHud(rt, fuente);

            SerializedObject so = new SerializedObject(hud);
            so.FindProperty("barraBateria").objectReferenceValue = barra;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(hud);
        }

        EditorSceneManager.MarkSceneDirty(escena);
        if (EditorSceneManager.SaveScene(escena)) hecho.Add("Barra de bateria en el MatchHUD de " + rutaEscena + " (escena guardada)");
        else avisos.Add("No se pudo guardar " + rutaEscena + ": guardala con Ctrl+S.");
    }

    // ---- Arena: junto al ammoText de GunSingle
    static void BarraEnArena(List<string> hecho, List<string> avisos)
    {
        if (!File.Exists(Abs(RutaArena)))
        {
            avisos.Add("No existe " + RutaArena + ": se salta la barra del single player.");
            return;
        }

        hecho.Add("Copia de seguridad: " + Respaldar(RutaArena));
        UnityEngine.SceneManagement.Scene escena = EditorSceneManager.OpenScene(RutaArena, OpenSceneMode.Single);
        GunSingle[] armas = Object.FindObjectsByType<GunSingle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (armas.Length == 0)
        {
            avisos.Add("No hay GunSingle en Arena.");
            return;
        }

        int conectadas = 0;
        foreach (GunSingle arma in armas)
        {
            Text ammo = arma.ammoText;
            if (ammo == null)
            {
                avisos.Add("GunSingle '" + arma.name + "' no tiene ammoText asignado: no se creo su barra.");
                continue;
            }
            RectTransform rtAmmo = ammo.rectTransform;
            RectTransform padre = rtAmmo.parent as RectTransform;
            if (padre == null)
            {
                avisos.Add("ammoText no esta dentro de un Canvas: no se creo la barra.");
                continue;
            }

            // El texto nuevo ("BATERIA 85%   PILAS 3") es mas largo: ancho 200, centrado y sin recortar, en blanco hueso
            rtAmmo.sizeDelta = new Vector2(200f, rtAmmo.sizeDelta.y);
            ammo.alignment = TextAnchor.MiddleCenter;
            ammo.horizontalOverflow = HorizontalWrapMode.Overflow;
            ammo.color = Texto;
            EditorUtility.SetDirty(ammo);

            BarraBateria barra = BuscarBarra(padre);
            if (barra == null)
            {
                // Justo debajo del texto: mismas anclas que ammoText, centrada en x
                float y = rtAmmo.anchoredPosition.y - rtAmmo.sizeDelta.y * 0.5f - 10f;
                barra = ConstruirBarra(padre, rtAmmo.anchorMin, new Vector2(0.5f, 0.5f),
                    new Vector2(rtAmmo.anchoredPosition.x, y), 200f, 12f, 12f, 2f, null, false);
            }
            barra.textoUI = ammo;       // el texto lo escribe la barra
            barra.texto = null;
            barra.etiquetaReserva = "PILAS";
            barra.reservaMaxima = 0;
            barra.Actualizar(arma.ammoMaxima > 0 ? 100f * arma.ammoCapacity / arma.ammoMaxima : 100f, arma.batteries);
            EditorUtility.SetDirty(barra);

            SerializedObject so = new SerializedObject(arma);
            so.FindProperty("barra").objectReferenceValue = barra;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(arma);
            conectadas++;
        }

        EditorSceneManager.MarkSceneDirty(escena);
        if (EditorSceneManager.SaveScene(escena)) hecho.Add("Barra de bateria bajo ammoText en el Canvas de Arena (" + conectadas + " arma(s) conectadas; escena guardada)");
        else avisos.Add("No se pudo guardar " + RutaArena + ": guardala con Ctrl+S.");
    }

    // ---------------------------------------------------------------- Utilidades
    static string Abs(string rutaAssets)
    {
        string proyecto = Path.GetDirectoryName(Application.dataPath);
        return Path.Combine(proyecto, rutaAssets);
    }

    // Copia el archivo a Backups/ (fuera de Assets) con fecha y hora
    static string Respaldar(string rutaAssets)
    {
        string proyecto = Path.GetDirectoryName(Application.dataPath);
        string carpeta = Path.Combine(proyecto, "Backups");
        Directory.CreateDirectory(carpeta);
        string nombre = Path.GetFileNameWithoutExtension(rutaAssets) + "_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + Path.GetExtension(rutaAssets);
        string destino = Path.Combine(carpeta, nombre);
        File.Copy(Abs(rutaAssets), destino, true);
        return destino;
    }

    static void AsegurarCarpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        string nombre = Path.GetFileName(ruta);
        AsegurarCarpeta(padre);
        AssetDatabase.CreateFolder(padre, nombre);
    }

    static void Resumen(string titulo, List<string> hecho, List<string> avisos, string siguiente)
    {
        foreach (string h in hecho) Log("OK: " + h);
        foreach (string a in avisos) Warn(a);

        string msg = titulo + " terminado.\n\nHecho:\n- " + string.Join("\n- ", hecho.ToArray());
        if (avisos.Count > 0)
        {
            msg += "\n\nAvisos (" + avisos.Count + "):\n- " + string.Join("\n- ", avisos.ToArray());
        }
        msg += "\n\n" + siguiente;
        EditorUtility.DisplayDialog("DarkShot - " + titulo, msg, "OK");
    }

    static void Log(string m) { Debug.Log("[DarkShot] " + m); }
    static void Warn(string m) { Debug.LogWarning("[DarkShot] " + m); }
}
