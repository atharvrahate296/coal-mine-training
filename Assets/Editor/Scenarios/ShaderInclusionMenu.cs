using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoalMineVR.Scenarios.Editor
{
    /// <summary>
    /// Adds the URP shaders that are used only from code to Graphics -> Always Included Shaders, so
    /// Android builds do not strip them. Safe to run again. Touches no material.
    /// </summary>
    public static class ShaderInclusionMenu
    {
        private const string Tag = "[ShaderInclusion] ";

        private static readonly string[] RequiredShaders =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Particles/Lit",
            "Universal Render Pipeline/Particles/Unlit"
        };

        [MenuItem("CoalMineVR/VR/Ensure Shaders Included")]
        public static void Run()
        {
            SerializedObject settings = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            SerializedProperty list = settings.FindProperty("m_AlwaysIncludedShaders");
            if (list == null)
            {
                Debug.LogError(Tag + "m_AlwaysIncludedShaders was not found. Nothing was changed.");
                return;
            }

            HashSet<Object> included = new HashSet<Object>();
            for (int i = 0; i < list.arraySize; i++)
                included.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);

            int added = 0;
            foreach (string shaderName in RequiredShaders)
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogError(Tag + "Shader not found in this project: " + shaderName);
                    continue;
                }

                if (!included.Add(shader))
                {
                    Debug.Log(Tag + "Already included: " + shaderName);
                    continue;
                }

                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                added++;
                Debug.Log(Tag + "Added: " + shaderName);
            }

            if (added > 0)
            {
                settings.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
            }

            Debug.Log(Tag + "Done. Added " + added + ", list size " + list.arraySize + ".");
        }
    }
}
