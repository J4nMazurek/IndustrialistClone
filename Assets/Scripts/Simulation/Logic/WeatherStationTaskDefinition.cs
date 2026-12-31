using UnityEngine;

[CreateAssetMenu(fileName = "WeatherStation", menuName = "Definitions/Tasks/Weather Station")]
public class WeatherStationTaskDefinition : BuildTaskDefinition
{
    public override BuildTask Create(Build build) => new WeatherStationTask(build);
}
