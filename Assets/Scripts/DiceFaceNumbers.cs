using UnityEngine;
using TMPro;

public class DiceFaceNumbers : MonoBehaviour
{
    [ContextMenu("Add Numbers to Dice Faces")]
    public void AddNumbersToDiceFaces()
    {
        Debug.Log("Starting to add numbers to dice faces...");

        // Find all face objects
        Transform[] faces = new Transform[6];
        faces[0] = transform.Find("Face1_Top");
        faces[1] = transform.Find("Face2_Bottom");
        faces[2] = transform.Find("Face3_Front");
        faces[3] = transform.Find("Face4_Back");
        faces[4] = transform.Find("Face5_Right");
        faces[5] = transform.Find("Face6_Left");

        // Positions offset from center (push out slightly from dice surface)
        Vector3[] positions = new Vector3[6];
        positions[0] = new Vector3(0, 0.51f, 0);    // Top
        positions[1] = new Vector3(0, -0.51f, 0);   // Bottom
        positions[2] = new Vector3(0, 0, 0.51f);    // Front
        positions[3] = new Vector3(0, 0, -0.51f);   // Back
        positions[4] = new Vector3(0.51f, 0, 0);    // Right
        positions[5] = new Vector3(-0.51f, 0, 0);   // Left

        // Rotations for each face to make text readable
        Quaternion[] rotations = new Quaternion[6];
        rotations[0] = Quaternion.Euler(90, 0, 0);    // Top
        rotations[1] = Quaternion.Euler(-90, 0, 0);   // Bottom
        rotations[2] = Quaternion.Euler(0, 0, 0);     // Front
        rotations[3] = Quaternion.Euler(0, 180, 0);   // Back
        rotations[4] = Quaternion.Euler(0, 90, 0);    // Right
        rotations[5] = Quaternion.Euler(0, -90, 0);   // Left

        for (int i = 0; i < 6; i++)
        {
            // Create TextMeshPro 3D object
            GameObject textObj = new GameObject($"Number{i + 1}");
            textObj.transform.SetParent(transform, false);
            textObj.transform.localPosition = positions[i];
            textObj.transform.localRotation = rotations[i];
            textObj.transform.localScale = new Vector3(0.15f, 0.15f, 0.15f);

            TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
            tmp.text = (i + 1).ToString();
            tmp.fontSize = 20;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.black;
            tmp.fontStyle = FontStyles.Bold;

            // Center the text mesh
            tmp.rectTransform.sizeDelta = new Vector2(8, 8);

            Debug.Log($"Added number {i + 1} at position {positions[i]}");
        }

        Debug.Log("Dice face numbers added successfully! You should see black numbers on each face.");
    }

    [ContextMenu("Remove All Numbers")]
    public void RemoveAllNumbers()
    {
        for (int i = 1; i <= 6; i++)
        {
            Transform numberObj = transform.Find($"Number{i}");
            if (numberObj != null)
            {
                DestroyImmediate(numberObj.gameObject);
                Debug.Log($"Removed Number{i}");
            }
        }
        Debug.Log("All numbers removed.");
    }
}
