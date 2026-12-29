using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using BinaryCharm.SemanticColorPalette;

public class PieceShooterPaletteProvider : MonoBehaviour
{
    private int activePaletteIndex = 0;
    private Transform spawnStaging;

    public void SetActivePaletteIndex(int paletteIndex)
    {
        this.activePaletteIndex = paletteIndex;
    }

    public int GetActivePaletteIndex()
    {
        return this.activePaletteIndex;
    }

    public GameObject InstantiatePiece(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
    {
        if (this.spawnStaging == null)
        {
            GameObject staging = new GameObject("Piece Spawn Staging");
            staging.SetActive(false);
            staging.transform.SetParent(transform, false);
            this.spawnStaging = staging.transform;
        }

        // Colorers apply the selected palette in OnEnable, so keep the piece inactive until it is set.
        GameObject piece = Instantiate(prefab, position, rotation, this.spawnStaging);
        piece.GetComponentInChildren<SCP_PaletteProvider>(true).SetActivePaletteIndex(this.activePaletteIndex);
        piece.transform.SetParent(parent, true);
        return piece;
    }
}
