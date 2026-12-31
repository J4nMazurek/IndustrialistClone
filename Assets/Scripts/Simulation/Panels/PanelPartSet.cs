using System;
using UnityEngine;

// The models of the buttons, levers, lamps and screens for control panels. Shared by all of them.
[CreateAssetMenu(fileName = "PanelParts", menuName = "Definitions/Panel Parts")]
public class PanelPartSet : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        [Tooltip("The key of the part in PanelTypes.")]
        public string Key;
        public GameObject Prefab;
    }

    [SerializeField] private Entry[] parts = Array.Empty<Entry>();

    public GameObject Find(string key) => Array.Find(parts, part => part.Key == key).Prefab;
}
