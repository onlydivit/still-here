using UnityEngine;
using UnityEngine.Rendering;

public static class TrespasserAppearance
{
    static GameObject Part(string mesh, Transform parent, Material material, Vector3 position)
    {
        var part = Object.Instantiate(Resources.Load<GameObject>("Trespasser/" + mesh), parent, false);
        part.name = mesh;
        part.transform.localPosition = position;
        foreach (var renderer in part.GetComponentsInChildren<MeshRenderer>())
            renderer.sharedMaterial = material;
        return part;
    }

    static Transform Dress(Transform parent, string joint, string mesh, Material material)
    {
        var pivot = parent.Find(joint);
        pivot.GetComponent<MeshRenderer>().enabled = false;
        pivot.localScale = Vector3.one;
        Part(mesh, pivot, material, Vector3.zero);
        return pivot;
    }

    public static void DressResident(Transform resident)
    {
        var cloth = Resources.Load<Material>("WaxedCanvas");
        var mask = Resources.Load<Material>("CrackedMask");
        var skin = resident.Find("Head").GetComponent<MeshRenderer>().sharedMaterial;
        var hair = resident.Find("Hair").GetComponent<MeshRenderer>();
        var dark = hair.sharedMaterial;
        hair.enabled = false;
        var coat = Dress(resident, "Coat", "Overcoat", cloth);
        coat.localScale = new Vector3(1, 1.12f, 1);
        coat.localRotation = Quaternion.Euler(6, 0, -2);
        var head = Dress(resident, "Head", "Hood", cloth);
        head.localRotation = Quaternion.Euler(7f, -4f, 13f);
        head.localPosition += new Vector3(.043f, -.054f, .103f);
        Part("Mask", head, mask, new Vector3(0f, -.006f, .023f));
        foreach (var side in new[] { "Left", "Right" })
        {
            var arm = Dress(resident, side + " sleeve", "Sleeve", cloth);
            arm.localPosition += new Vector3(0,.028f,.02f);
            var hand = Part("Hand", arm, skin, new Vector3(0, -.326f, .118f));
            if (side == "Left")
                Part("Bar", hand.transform, dark, new Vector3(-.026f, -.05f, .031f));
            Dress(resident, side + " trouser", "Trousers", dark);
        }
    }

    public static void AttachTorch(Transform emitter)
    {
        var housing = Part("TorchShell", emitter, Resources.Load<Material>("WaxedCanvas"), Vector3.zero);
        housing.transform.localRotation = Quaternion.Euler(90, 0, 0);
        foreach (var renderer in housing.GetComponentsInChildren<MeshRenderer>())
            renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    public static void FurnishEntry(Transform house)
    {
        var entry = house.Find("Entry");
        var oak = entry.Find("Wall oak").GetComponent<MeshRenderer>().sharedMaterial;
        var console = Part("HallConsole", entry, oak, new Vector3(-1.93f, .01f, 3.12f));
        var collider = console.AddComponent<BoxCollider>();
        collider.center = new Vector3(0, .43f, 0);
        collider.size = new Vector3(1.18f, .86f, .46f);
        Part("HallFrame", entry, oak, new Vector3(-1.93f, 1.72f, 3.38f));
        var photo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.Destroy(photo.GetComponent<Collider>());
        photo.name = "The sisters";
        photo.transform.SetParent(entry, false);
        photo.transform.localPosition = new Vector3(-1.93f, 1.72f, 3.35f);
        photo.transform.localScale = new Vector3(.52f,.68f,1);
        photo.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Sisters");
        Part("Casing", entry, oak, new Vector3(0,0,3.385f));
        Part("Books", entry, oak, new Vector3(-2.24f,.875f,3.1f));
        var paper = entry.Find("Wall plaster").GetComponent<MeshRenderer>().sharedMaterial;
        Part("Letters", entry, paper, new Vector3(-1.67f,.88f,3.12f)).transform.localScale = Vector3.one * .7f;
        Part("Letters", entry, paper, new Vector3(-1.25f,.014f,2.36f));
        Part("Rack", entry, oak, new Vector3(1.96f,1.94f,3.36f));
        var cloth = Resources.Load<Material>("WaxedCanvas");
        var hanging = Part("Overcoat", entry, cloth, new Vector3(1.82f,1.49f,3.19f));
        hanging.transform.localScale = new Vector3(.72f,1.15f,.61f);
        hanging.transform.localRotation = Quaternion.Euler(0,174,4);
        foreach (int side in new[] {-1,1})
        {
            var sleeve = Part("Sleeve", entry, cloth, new Vector3(1.82f+.17f*side,1.47f,3.16f));
            sleeve.transform.localRotation = Quaternion.Euler(0,175,side*8);
        }
    }
}
