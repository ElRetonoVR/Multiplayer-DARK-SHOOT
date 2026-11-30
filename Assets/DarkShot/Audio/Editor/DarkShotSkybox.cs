using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu 17: cielo nocturno del Lobby (panorama equirectangular 2048x1024 de Screaming Brain Studios, CC0).
//   - Ajusta la importacion de las texturas de Assets/DarkShot/Skybox (sin mipmaps para que no se vea la costura,
//     maximo 2048, U repetida y V fija).
//   - Crea M_SkyNight_12 y M_SkyNight_15 (shader Skybox/Panoramic, Latitude Longitude, 360 grados).
//   - Pone M_SkyNight_12 como Skybox del Lobby y guarda la escena. Para usar el otro cielo: Window > Rendering >
//     Lighting > Environment > Skybox Material = M_SkyNight_15.
public static class DarkShotSkybox
{
    const string Carpeta = "Assets/DarkShot/Skybox";
    const string RutaLobby = "Assets/Scenes/Lobby.unity";
    static readonly string[] Cielos = { "12", "15" };
    const string CieloLobby = "12";

    [MenuItem("DarkShot/17. Cielo nocturno en el Lobby")]
    public static void Configurar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("DarkShot", "Sal del modo Play antes de ejecutar este paso.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Material elegido = null;
        string resumen = "";
        foreach (string n in Cielos)
        {
            string rutaTex = Carpeta + "/SBS_Panorama_Sky_" + n + ".png";
            TextureImporter ti = AssetImporter.GetAtPath(rutaTex) as TextureImporter;
            if (ti == null) { resumen += "Falta " + rutaTex + "\n"; continue; }
            ti.textureType = TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.mipmapEnabled = false;          // con mipmaps el shader panoramico deja una linea en la costura
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 2048;
            ti.sRGBTexture = true;
            ti.SaveAndReimport();

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(rutaTex);
            string rutaMat = Carpeta + "/M_SkyNight_" + n + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(rutaMat);
            Shader sh = Shader.Find("Skybox/Panoramic");
            if (sh == null) { resumen += "No se encontro el shader Skybox/Panoramic\n"; break; }
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, rutaMat);
            }
            m.shader = sh;
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Mapping", 1f);   // Latitude Longitude Layout
            m.SetFloat("_ImageType", 0f); // 360 grados
            m.SetFloat("_Exposure", 1f);
            m.SetFloat("_Rotation", 0f);
            m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            m.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            EditorUtility.SetDirty(m);
            resumen += "Material " + rutaMat + "\n";
            if (n == CieloLobby) elegido = m;
        }
        AssetDatabase.SaveAssets();

        if (elegido == null)
        {
            EditorUtility.DisplayDialog("DarkShot - Paso 17", "No se configuro el cielo:\n" + resumen, "OK");
            return;
        }

        UnityEngine.SceneManagement.Scene lobby = EditorSceneManager.OpenScene(RutaLobby, OpenSceneMode.Single);
        RenderSettings.skybox = elegido;
        DynamicGI.UpdateEnvironment();

        // La camara del jugador tiene que limpiar con el Skybox para verlo
        int camaras = 0;
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.clearFlags != CameraClearFlags.Skybox)
            {
                c.clearFlags = CameraClearFlags.Skybox;
                EditorUtility.SetDirty(c);
                camaras++;
            }
        }
        EditorSceneManager.MarkSceneDirty(lobby);
        EditorSceneManager.SaveScene(lobby);

        resumen += "Lobby: Skybox = " + elegido.name + (camaras > 0 ? " (" + camaras + " camaras pasadas a Skybox)" : "") + "\nEscena guardada.";
        Debug.Log("[DarkShot] Paso 17\n" + resumen);
        EditorUtility.DisplayDialog("DarkShot - Paso 17", resumen, "OK");
    }
}
