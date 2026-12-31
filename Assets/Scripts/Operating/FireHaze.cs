using System;
using System.Collections.Generic;
using UnityEngine;

// The glow and the haze in a furnace with a fire in it, so what is behind the flame looks hot instead of cold and empty.
// Sits on "Fire haze", below "Operating". The child is a box that is copied for every furnace the player is close to.
public class FireHaze : MonoBehaviour
{
    [Serializable]
    private class Furnace
    {
        public BuildDefinition Definition;
        [Tooltip("The inside of the furnace, in metres in the model.")]
        public Bounds Inside = new(Vector3.up, Vector3.one);
        [Tooltip("The reading for how hard it burns. With _Color behind it: how much air it gets.")]
        public string Reading = "Fire";
    }

    private class Haze
    {
        public OperatedModel Machine;
        public Renderer Renderer;
        public Func<float> GetStrength, GetAir;
    }

    private static readonly int StrengthId = Shader.PropertyToID("_Strength"), ColorId = Shader.PropertyToID("_Color");

    [SerializeField] private MachineOperating operating;
    [SerializeField] private Renderer template;
    [SerializeField] private Furnace[] furnaces = Array.Empty<Furnace>();

    private readonly List<Haze> hazes = new();
    private MaterialPropertyBlock block;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        template.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        for (int i = hazes.Count - 1; i >= 0; i--)
        {
            if (Contains(operating.Near, hazes[i].Machine)) continue;
            Destroy(hazes[i].Renderer.gameObject);
            hazes.RemoveAt(i);
        }
        foreach (OperatedModel machine in operating.Near) AddTo(machine);
        foreach (Haze haze in hazes) Show(haze);
    }

    private static bool Contains(IReadOnlyList<OperatedModel> machines, OperatedModel machine)
    {
        foreach (OperatedModel one in machines)
            if (one == machine) return true;
        return false;
    }

    private void AddTo(OperatedModel machine)
    {
        Furnace furnace = Array.Find(furnaces, one => one.Definition == machine.Build.Definition);
        if (furnace == null || hazes.Exists(haze => haze.Machine == machine)) return;
        if (!machine.Build.Board.TryGetReading(furnace.Reading, out Func<float> strength)) return;

        Renderer box = Instantiate(template, machine.Model.TransformPoint(furnace.Inside.center), machine.Model.rotation, transform);
        box.transform.localScale = furnace.Inside.size;
        box.gameObject.SetActive(true);
        hazes.Add(new Haze { Machine = machine, Renderer = box, GetStrength = strength, GetAir = FlamePart.FindAir(machine.Build.Board, furnace.Reading) });
    }

    private void Show(Haze haze)
    {
        float strength = haze.GetStrength();
        haze.Renderer.enabled = strength > 0.001f;
        if (!haze.Renderer.enabled) return;
        block.SetFloat(StrengthId, strength);
        block.SetVector(ColorId, operating.Settings.Flames.GetHaze(haze.GetAir?.Invoke() ?? 0.5f));
        haze.Renderer.SetPropertyBlock(block);
    }
}
