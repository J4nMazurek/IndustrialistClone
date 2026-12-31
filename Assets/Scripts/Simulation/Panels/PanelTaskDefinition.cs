using System;
using UnityEngine;

[CreateAssetMenu(fileName = "ControlPanel", menuName = "Definitions/Tasks/Control Panel")]
public class PanelTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("Width and height of every plate in units of 5 cm, from the lowest to the highest: Plate_01, Plate_02 on the model. They are all as wide.")]
    [field: SerializeField] public Vector2Int[] Plates { get; private set; } = { new(38, 14) };

    [field: Tooltip("The models of everything that can be on it.")]
    [field: SerializeField] public PanelPartSet Parts { get; private set; }

    public override BuildTask Create(Build build) => new PanelTask(build, this);
}
