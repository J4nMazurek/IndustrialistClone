using System;
using System.Collections.Generic;
using UnityEngine;

public class WorldController : MonoBehaviour
{
    public World world;
    public BuildRegistry buildRegistry;

    void Awake()
    {
        world = new World();
    }
}