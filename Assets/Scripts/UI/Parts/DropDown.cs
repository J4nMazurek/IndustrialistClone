using System;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// A button that shows what was picked and opens a list with everything there is to pick. For a setting with words.
public class DropDown : Button
{
    public event Action Opening;
    public event Action<int> Picked;

    private readonly string[] options, groups, groupOrder;
    private readonly Label text;
    private int chosen;

    // groups has a heading for every option, in the order of groupOrder. Both null = one list without headings.
    public DropDown(string[] options, int chosen, string[] groups = null, string[] groupOrder = null)
    {
        (this.options, this.chosen, this.groups, this.groupOrder) = (options, chosen, groups, groupOrder);
        focusable = false;
        AddToClassList("gate-option");
        AddToClassList("drop-down");
        Add(text = Text(options[chosen]));
        Add(CreateBox("drop-down-arrow"));
        clicked += Open;
        RegisterCallback<DetachFromPanelEvent>(_ => list?.Close());
    }

    private DropDownList list;

    private void Open()
    {
        Opening?.Invoke();
        if (panel == null) return;   // that filled the panel again
        list = new DropDownList(this, picked =>
        {
            chosen = picked;
            text.text = options[picked];
            Picked?.Invoke(picked);
        });
        if (groups == null)
            for (int i = 0; i < options.Length; i++) list.AddOption(i, options[i], i == chosen);
        else
            foreach (string group in groupOrder)
            {
                list.AddHeading(group);
                for (int i = 0; i < options.Length; i++)
                    if (groups[i] == group) list.AddOption(i, options[i], i == chosen);
            }
    }
}
