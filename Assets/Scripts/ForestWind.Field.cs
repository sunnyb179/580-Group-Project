using UnityEngine;

public sealed partial class ForestWind
{
    private void JoinField()
    {
        fieldScene = gameObject.scene.handle;
        ForestWindField owner = Fields.TryGetValue(fieldScene, out SharedField current) &&
            current.Owner != null && current.Owner.isActiveAndEnabled
            ? current.Owner
            : ForestWindField.FindInScene(gameObject.scene);
        if (owner != null)
        {
            field = owner.AcquireSimulation();
        }
        if (field == null && !Fields.TryGetValue(fieldScene, out field))
        {
            field = new SharedField
            {
                Origin = XZ(transform.position) + fieldOffset,
                Background = backgroundWind,
                GustCenter = gustCenter,
                GustWidth = gustWidth,
                GustDuration = gustDuration,
                GustAcceleration = gustAcceleration
            };
            field.Reset();
            Fields.Add(fieldScene, field);
        }

        field?.Trees.Add(this);
    }

    private void LeaveField()
    {
        if (field == null) return;
        field.Trees.Remove(this);
        RemoveUnusedField(fieldScene, field);
        field = null;
    }

    internal static SharedField AcquireSceneField(ForestWindField owner)
    {
        int scene = owner.gameObject.scene.handle;
        if (!Fields.TryGetValue(scene, out SharedField shared))
        {
            shared = new SharedField();
            Fields.Add(scene, shared);
        }

        if (shared.Owner != null && shared.Owner != owner) return null;
        bool changedOwner = shared.Owner != owner;
        shared.Owner = owner;
        ConfigureSceneField(shared, owner, changedOwner);
        return shared;
    }

    internal static void ConfigureSceneField(SharedField shared, ForestWindField owner, bool force = false)
    {
        float cellWidth = owner.Size / GridSize;
        Vector2 center = owner.GustPosition01 * owner.Size;
        if (!force && shared.Origin == owner.Origin &&
            Mathf.Approximately(shared.Grid.CellWidth, cellWidth) &&
            shared.Background == owner.BackgroundWind && shared.GustCenter == center &&
            Mathf.Approximately(shared.GustWidth, owner.GustWidth) &&
            Mathf.Approximately(shared.GustDuration, owner.GustDuration) &&
            Mathf.Approximately(shared.GustAcceleration, owner.GustAcceleration)) return;

        shared.Origin = owner.Origin;
        shared.Grid.SetCellWidth(cellWidth);
        shared.Background = owner.BackgroundWind;
        shared.GustCenter = center;
        shared.GustWidth = owner.GustWidth;
        shared.GustDuration = owner.GustDuration;
        shared.GustAcceleration = owner.GustAcceleration;
        shared.Reset();
    }

    internal static bool IsSceneField(ForestWindField owner, SharedField shared)
    {
        return shared != null && shared.Owner == owner &&
            Fields.TryGetValue(owner.gameObject.scene.handle, out SharedField current) &&
            ReferenceEquals(current, shared);
    }

    internal static void ReleaseSceneField(ForestWindField owner, SharedField shared)
    {
        if (shared == null || shared.Owner != owner) return;
        shared.Owner = null;
        RemoveUnusedField(owner.gameObject.scene.handle, shared);
    }

    private static void RemoveUnusedField(int scene, SharedField shared)
    {
        if (shared.Users != 0 || shared.Owner != null) return;
        if (Fields.TryGetValue(scene, out SharedField current) && ReferenceEquals(current, shared))
            Fields.Remove(scene);
    }
}
