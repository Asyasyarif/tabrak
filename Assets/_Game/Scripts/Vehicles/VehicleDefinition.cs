using UnityEngine;

namespace RoadCombat.Vehicles
{
    public sealed class VehicleDefinition : ScriptableObject
    {
        public string id;
        public string displayNameKey;
        public GameObject prefab;
        public VehicleHandlingProfile handlingProfile;
        public float maxHealth = 180f;
        public float[] damageStageThresholds = { 0.75f, 0.5f, 0.25f };
        public string abilityId;
    }
}
