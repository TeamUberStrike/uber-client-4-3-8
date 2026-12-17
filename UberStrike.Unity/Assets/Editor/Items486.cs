using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The 4.3.10.1 items that 4.3.8 did not have (ItemAssetBundle 43101), taken from the ForgeRipper export of 4.8.6
// (TeamUberStrike/uber-4-8-6, branch unity6) into Artwork/Items486. Items486/Items486.json lists them:
//   id        the item id in 4.3.8 (the server needs a row with this id): the Steam (4.8.6) id where 4.3.8 does not
//             use it yet, else 3000 and up (steamIdUsedIn438By names the 4.3.8 item that has the Steam id)
//   id486     the item's Steam (4.8.6) id (its stats, prices and description in the 4.8.6 item data)
//   prefab    the prefab under Assets/
//   icon      the shop icon under Assets/ (empty: the weapon template's icon)
//   template  weapons only: the 4.3.8 weapon with the same behaviour in 4.8.6 (class, zoom, secondary action,
//             auto fire). Its 4.3.8 settings are copied, because 4.8.6 keeps these in other units.
public static class Items486
{
    [System.Serializable]
    public class Entry
    {
        public string name;
        public string display;
        public int id;
        public int id486;
        public string type;
        public int class486;
        public string prefab;
        public string icon;
        public string template;
    }

    [System.Serializable]
    private class EntryList
    {
        public List<Entry> items;
    }

    private const string MappingPath = "Assets/Editor/Items486/Items486.json";

    // the weapon settings 4.3.8 keeps in the prefab (the server sends damage, ammo, rate of fire, ...)
    private static readonly string[] WeaponFields =
    {
        "_hasAutomaticFire", "_zoomInformation", "_secondaryAction", "_secondaryActionReticule",
        "_combatRange", "_tier", "_maxConcurrentProjectiles", "_inputHandler"
    };

    public static List<Entry> Load()
    {
        return JsonUtility.FromJson<EntryList>("{\"items\":" + File.ReadAllText(MappingPath) + "}").items;
    }

    // Item id, shop icon and (weapons) the template's settings on every prefab.
    [MenuItem("Cmune Tools/Items486/Apply Ids, Icons and Weapon Settings")]
    public static void Apply()
    {
        int done = 0;
        foreach (Entry e in Load())
        {
            string path = "Assets/" + e.prefab;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
            {
                Debug.LogError("Items486: no prefab at " + path);
                continue;
            }

            BaseUnityItem item = root.GetComponent<BaseUnityItem>();
            if (item == null)
            {
                Debug.LogError("Items486: no item component on " + path);
                PrefabUtility.UnloadPrefabContents(root);
                continue;
            }

            WeaponItem template = null;
            if (!string.IsNullOrEmpty(e.template))
            {
                GameObject t = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/" + e.template);
                template = t ? t.GetComponent<WeaponItem>() : null;
                if (template == null) Debug.LogError("Items486: no template weapon at " + e.template + " for " + e.name);
            }

            SerializedObject so = new SerializedObject(item);
            so.FindProperty("_itemId").intValue = e.id;

            Texture2D icon = string.IsNullOrEmpty(e.icon) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/" + e.icon);
            if (icon == null && template != null) icon = template.Icon;
            so.FindProperty("_icon").objectReferenceValue = icon;

            if (item is WeaponItem && template != null)
            {
                SerializedObject ts = new SerializedObject(template);
                foreach (string field in WeaponFields)
                    so.CopyFromSerializedProperty(ts.FindProperty("_config." + field));
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            done++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Items486: applied to " + done + " items");
    }

    // Appends the items to the UnityItemConfiguration lists in Latest.unity (the lists are not rebuilt, so the
    // existing entries stay as they are).
    [MenuItem("Cmune Tools/Items486/Add Items To Latest Scene")]
    public static void AddToScene()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Latest.unity", OpenSceneMode.Single);
        UnityItemConfiguration config = Object.FindObjectOfType<UnityItemConfiguration>(true);
        if (config == null)
        {
            Debug.LogError("Items486: no UnityItemConfiguration in Latest.unity");
            return;
        }

        int weapons = 0, gear = 0;
        foreach (Entry e in Load())
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/" + e.prefab);
            if (go == null)
            {
                Debug.LogError("Items486: no prefab at " + e.prefab);
                continue;
            }

            WeaponItem w = go.GetComponent<WeaponItem>();
            GearItem g = go.GetComponent<GearItem>();
            if (w != null && !config.UnityItemsWeapons.Contains(w))
            {
                config.UnityItemsWeapons.Add(w);
                weapons++;
            }
            else if (g != null && !config.UnityItemsGear.Contains(g))
            {
                config.UnityItemsGear.Add(g);
                gear++;
            }
        }

        EditorUtility.SetDirty(config);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Items486: added " + weapons + " weapons and " + gear + " gear items to Latest.unity");
    }

    // Batch mode: -executeMethod Items486.ImportBatch
    public static void ImportBatch()
    {
        Apply();
        AddToScene();
    }
}
