using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class PiecePaletteTests
{
    [TestCase("Triangle", 0, true)]
    [TestCase("Triangle", 1, true)]
    [TestCase("Triangle", 2, false)]
    [TestCase("TriangleSmall", 1, true)]
    [TestCase("Triangle_bonus", 1, true)]
    public void SpawnedPieceUsesSelectedPaletteImmediately(string prefabName, int paletteIndex, bool parentActive)
    {
        var owner = new GameObject("Palette test");
        var parent = new GameObject("Piece parent");
        parent.SetActive(parentActive);

        try
        {
            Type shooterProviderType = Type.GetType("PieceShooterPaletteProvider, Assembly-CSharp", true);
            Type paletteProviderType = Type.GetType(
                "BinaryCharm.SemanticColorPalette.SCP_PaletteProvider, BinaryCharm.SemanticColorPalette.Runtime", true);
            Type colorerType = Type.GetType(
                "BinaryCharm.SemanticColorPalette.Colorers.Renderers.SCP_SpriteRendererColorer, BinaryCharm.SemanticColorPalette.Runtime", true);
            Component shooterProvider = owner.AddComponent(shooterProviderType);
            shooterProviderType.GetMethod("SetActivePaletteIndex").Invoke(shooterProvider, new object[] { paletteIndex });
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Bomb Pieces/{prefabName}.prefab");
            Assert.That(prefab, Is.Not.Null);
            var piece = (GameObject)shooterProviderType.GetMethod("InstantiatePiece").Invoke(
                shooterProvider, new object[] { prefab, Vector3.zero, Quaternion.identity, parent.transform });

            Assert.That(piece.transform.parent, Is.EqualTo(parent.transform));
            Assert.That(piece.activeSelf, Is.True);
            if (!parentActive)
            {
                Assert.That(piece.activeInHierarchy, Is.False);
                parent.SetActive(true);
            }

            Component provider = piece.GetComponentInChildren(paletteProviderType, true);
            Assert.That(provider, Is.Not.Null);
            Assert.That(paletteProviderType.GetMethod("GetActivePaletteIndex").Invoke(provider, null), Is.EqualTo(paletteIndex));
            object palette = paletteProviderType.GetMethod("GetPalette").Invoke(provider, null);
            Assert.That(palette, Is.Not.Null);

            int checkedColorers = 0;
            foreach (Component colorer in piece.GetComponentsInChildren(colorerType))
            {
                if (!((Behaviour)colorer).enabled ||
                    new SerializedObject(colorer).FindProperty("m_rPaletteProvider").objectReferenceValue != provider)
                    continue;

                object colorId = colorerType.GetMethod("GetColorId").Invoke(colorer, null);
                var expected = (Color)palette.GetType().GetMethod("GetColor").Invoke(palette, new[] { colorId });
                Assert.That(colorer.GetComponent<SpriteRenderer>().color, Is.EqualTo(expected), colorer.name);
                checkedColorers++;
            }
            Assert.That(checkedColorers, Is.GreaterThan(0));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Object.DestroyImmediate(parent);
        }
    }
}
