using UnityEngine;

public sealed class RaceRoster : ScriptableObject
{
    public DuelDriverAppearance[] drivers;
    // Centres of the painted starting brackets, in the start-grid mesh's local space.
    public Vector3[] gridSlots;
}
