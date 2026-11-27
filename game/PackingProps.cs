using Godot;

namespace FaultlineDemo;

public partial class Faultline
{
    private ImportedProp cartonMesh = null!, ventedCrateMesh = null!, storageCartMesh = null!;
    private Stock cardboard = null!;

    private void LoadPackingProps()
    {
        cartonMesh = LoadProp("cardboard_box_01");
        ventedCrateMesh = LoadProp("plastic_crate_02");
        storageCartMesh = LoadProp("industrial_storage_cart");
        cardboard = timber with { Name = "Cardboard", Dust = new Color("#c5a276") };
    }

    private void BuildPackingStation(Vector3 at, float yaw, float height)
    {
        Basis heading = new(Vector3.Up, yaw);
        StackCartons(at, yaw + 0.07f, height, 3);
        StackCartons(at + heading * new Vector3(0.69f, 0, 0.11f), yaw - 0.18f, height * 0.88f, 2);
        StackCartons(at + heading * new Vector3(0.97f, 0, -0.85f), yaw + 0.20f, height * 0.83f, 2);

        Vector3 crates = at + heading * new Vector3(0.79f, 0, 0.96f);
        LooseAsset("Vented parts crate", ventedCrateMesh, crates, 0.30f, polymer, 4.8f, yaw + 0.12f);
        LooseAsset("Vented parts crate", ventedCrateMesh, crates + Vector3.Up * 0.30f, 0.26f, polymer, 3.6f, yaw + 0.12f);
        LooseAsset("Steel storage cart", storageCartMesh, at + heading * new Vector3(-1.32f, 0, -0.30f), 1.13f,
            steel, 33, yaw - 0.14f);
    }

    private void StackCartons(Vector3 feet, float yaw, float height, int layers)
    {
        Basis heading = new(Vector3.Up, yaw);
        for (int layer = 0; layer < layers; layer++)
        {
            float size = height * (1 - 0.14f * layer);
            bool alternate = layer % 2 != 0;
            float stagger = alternate ? 1 : -1;
            float rotation = yaw + stagger * 0.055f + (alternate ? Mathf.Pi : 0);
            Vector3 offset = heading * new Vector3(stagger * 0.022f, 0, layer * 0.014f);
            LooseProp box = LooseAsset("Cardboard carton", cartonMesh, feet + offset, size, cardboard,
                6.2f * size, rotation);
            box.Body.Friction = 0.55f;
            box.Body.Restitution = 0.04f;
            feet += Vector3.Up * size;
        }
    }
}
