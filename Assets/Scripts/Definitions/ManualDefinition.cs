using UnityEngine;

// A manual that lies in a building, for a part of its model named Manual_... . What is on its pages is in a text file,
// see ManualText for how to write one. Create one with: Create > Definitions > Manual, and list it on the building.
[CreateAssetMenu(fileName = "Manual", menuName = "Definitions/Manual")]
public class ManualDefinition : ScriptableObject
{
    [field: Tooltip("Operation = the part of the model named Manual_Operation.")]
    [field: SerializeField] public string Part { get; private set; }

    [field: Header("Front page")]
    [field: SerializeField] public string Title { get; private set; }
    [field: Tooltip("Like RX-1-OP. Also at the top of every page.")]
    [field: SerializeField] public string Number { get; private set; }
    [field: SerializeField] public string Revision { get; private set; }

    [field: Header("Pages")]
    [field: SerializeField] public TextAsset Text { get; private set; }
    [field: Tooltip("Black on see-through, they get the colour of the ink. ![Panel] in the text shows the one named Panel.")]
    [field: SerializeField] public Texture2D[] Drawings { get; private set; } = { };

    [field: Header("Look")]
    [field: SerializeField] public Color Paper { get; private set; } = new(0.95f, 0.93f, 0.87f);
    [field: SerializeField] public Color Ink { get; private set; } = new(0.12f, 0.13f, 0.16f);
    [field: Tooltip("Of the cover, the tabs and the headings.")]
    [field: SerializeField] public Color Cover { get; private set; } = new(0.1f, 0.25f, 0.45f);
    [field: Tooltip("Empty = the font of the HUD.")]
    [field: SerializeField] public Font Font { get; private set; }

    public Texture2D FindDrawing(string drawing) => System.Array.Find(Drawings, image => image != null && image.name == drawing);
}
