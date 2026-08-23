using UnityEditor;
using UnityEngine;

/// <summary>
/// Convierte materiales Built-in / ASE (rosa en URP) a Universal Render Pipeline/Lit.
/// Menú: Tools → Convert Built-in Materials to URP (...)
/// </summary>
public static class BuiltinToURPConverter
{
    [MenuItem("Tools/Convert Built-in Materials to URP (Selected Folder)")]
    public static void ConvertSelectedFolder()
    {
        string[] guids = Selection.assetGUIDs;
        if (guids.Length == 0)
        {
            EditorUtility.DisplayDialog("Converter", "Selecciona una carpeta en el Project primero.", "OK");
            return;
        }

        string folderPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            EditorUtility.DisplayDialog("Converter", "Selecciona una CARPETA (no un archivo).", "OK");
            return;
        }

        ConvertFolder(folderPath, forceNonUrp: true);
    }

    [MenuItem("Tools/Convert Built-in Materials to URP (ALL ExternalResources)")]
    public static void ConvertAllExternalResources()
    {
        ConvertFolder("Assets/ExternalResources", forceNonUrp: true);
    }

    [MenuItem("Tools/Convert Built-in Materials to URP (_DLNK only)")]
    public static void ConvertDlnkOnly()
    {
        ConvertFolder("Assets/ExternalResources/_DLNK", forceNonUrp: true);
    }

    private static void ConvertFolder(string folderPath, bool forceNonUrp)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            EditorUtility.DisplayDialog(
                "Converter",
                "No se encontró 'Universal Render Pipeline/Lit'. ¿URP instalado?",
                "OK");
            return;
        }

        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { folderPath });
        int converted = 0;
        int skipped = 0;
        int alreadyUrp = 0;

        try
        {
            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                EditorUtility.DisplayProgressBar(
                    "Convirtiendo materiales...",
                    path,
                    matGuids.Length > 0 ? (float)i / matGuids.Length : 1f);

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                    continue;

                string currentShaderName = mat.shader != null ? mat.shader.name : "";

                if (IsUrpShader(currentShaderName))
                {
                    alreadyUrp++;
                    skipped++;
                    continue;
                }

                bool shouldConvert = IsBuiltinStandardFamily(currentShaderName)
                                     || IsDlnkOrAseShader(currentShaderName)
                                     || IsMissingOrErrorShader(currentShaderName)
                                     || (forceNonUrp && !string.IsNullOrEmpty(currentShaderName));

                if (!shouldConvert)
                {
                    skipped++;
                    continue;
                }

                // Guardar props comunes antes de cambiar shader
                Texture mainTex = GetTex(mat, "_MainTex", "_BaseMap", "_AlbedoTop");
                Texture bumpMap = GetTex(mat, "_BumpMap", "_BumpMapTop", "_NormalMap");
                Texture metallicMap = GetTex(mat, "_MetallicGlossMap", "_MetallicGlossMap", "_MetalnessTop");
                Texture occlusionMap = GetTex(mat, "_OcclusionMap");
                Texture emissionMap = GetTex(mat, "_EmissionMap");

                Color color = GetColor(mat, "_Color", "_BaseColor", "_ColorA");
                float metallic = GetFloat(mat, "_Metallic", 0f);
                float smoothness = GetFloat(mat, "_Glossiness", GetFloat(mat, "_Smoothness", 0.5f));
                float cutoff = GetFloat(mat, "_Cutoff", 0.5f);
                bool useCutout = currentShaderName.IndexOf("Leaves", System.StringComparison.OrdinalIgnoreCase) >= 0
                                 || currentShaderName.IndexOf("Cutout", System.StringComparison.OrdinalIgnoreCase) >= 0
                                 || mat.IsKeywordEnabled("_USEALPHA_ON")
                                 || HasAlphaCutoutQueue(mat);

                mat.shader = urpLit;

                if (mainTex != null)
                {
                    mat.SetTexture("_BaseMap", mainTex);
                    if (mat.HasProperty("_MainTex"))
                        mat.SetTexture("_MainTex", mainTex);
                }

                if (bumpMap != null)
                {
                    mat.SetTexture("_BumpMap", bumpMap);
                    mat.EnableKeyword("_NORMALMAP");
                }

                if (metallicMap != null)
                {
                    mat.SetTexture("_MetallicGlossMap", metallicMap);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }

                if (occlusionMap != null)
                {
                    mat.SetTexture("_OcclusionMap", occlusionMap);
                    mat.EnableKeyword("_OCCLUSIONMAP");
                }

                if (emissionMap != null)
                {
                    mat.SetTexture("_EmissionMap", emissionMap);
                    mat.EnableKeyword("_EMISSION");
                }

                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);

                if (useCutout)
                {
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", cutoff);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    mat.SetOverrideTag("RenderType", "TransparentCutout");
                }

                EditorUtility.SetDirty(mat);
                converted++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Converter",
            $"Carpeta: {folderPath}\n" +
            $"Convertidos: {converted}\n" +
            $"Ya URP / omitidos: {skipped} (ya URP: {alreadyUrp})\n" +
            $"Total: {matGuids.Length}",
            "OK");

        Debug.Log(
            $"[BuiltinToURPConverter] Convertidos={converted} Omitidos={skipped} " +
            $"YaURP={alreadyUrp} Carpeta={folderPath}");
    }

    private static bool IsUrpShader(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;
        return name.StartsWith("Universal Render Pipeline/")
               || name.StartsWith("Shader Graphs/");
    }

    private static bool IsBuiltinStandardFamily(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;
        return name == "Standard"
               || name == "Standard (Specular setup)"
               || name == "Legacy Shaders/Diffuse"
               || name == "Legacy Shaders/Bumped Diffuse"
               || name.StartsWith("Standard")
               || name.StartsWith("Legacy Shaders/");
    }

    private static bool IsDlnkOrAseShader(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;
        return name.StartsWith("DLNK Shaders/")
               || name.Contains("ASE")
               || name.Contains("TopBottom")
               || name.Contains("LeavesAnim")
               || name.Contains("WaterRefract");
    }

    private static bool IsMissingOrErrorShader(string name)
    {
        if (string.IsNullOrEmpty(name))
            return true;
        return name == "Hidden/InternalErrorShader"
               || name.Contains("InternalErrorShader");
    }

    private static bool HasAlphaCutoutQueue(Material mat)
    {
        return mat.renderQueue >= 2450 && mat.renderQueue < 3000;
    }

    private static Texture GetTex(Material mat, params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (mat.HasProperty(names[i]))
            {
                var t = mat.GetTexture(names[i]);
                if (t != null)
                    return t;
            }
        }

        return null;
    }

    private static Color GetColor(Material mat, params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (mat.HasProperty(names[i]))
                return mat.GetColor(names[i]);
        }

        return Color.white;
    }

    private static float GetFloat(Material mat, string name, float fallback)
    {
        if (mat.HasProperty(name))
            return mat.GetFloat(name);
        return fallback;
    }
}
