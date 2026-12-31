using UnityEngine;

// The covers on the open ends of a pipe fixture. In the model they are called Cap_01, Cap_02... in the order of the ports.
public static class FixtureCaps
{
    private const string Prefix = "Cap_";

    // openPorts: see FixtureVersions.GetOpenPorts
    public static void Show(Transform model, int openPorts)
    {
        foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            if (part.name.StartsWith(Prefix) && int.TryParse(part.name.Substring(Prefix.Length), out int port))
                part.gameObject.SetActive((openPorts & 1 << (port - 1)) != 0);
    }
}
