using System;
using System.Collections.Generic;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Testing
{
    // Compare local sockets, since the deck moves throughout the interaction.
    internal sealed class TrayObservation
    {
        readonly List<(Transform item, Vector3 position, Quaternion rotation, Vector3 lip)> stock = new();
        Transform lifted;
        bool tasted;

        internal TrayObservation(RefreshmentTray tray)
        {
            var servings = new SerializedObject(tray).FindProperty("servings");
            for (int i = 0; i < servings.arraySize; i++)
            {
                var entry = servings.GetArrayElementAtIndex(i);
                var item = (Transform)entry.FindPropertyRelative("item").objectReferenceValue;
                stock.Add((item, item.localPosition, item.localRotation, entry.FindPropertyRelative("lip").vector3Value));
            }
        }

        internal void Sample(Component user)
        {
            foreach (var serving in stock)
            {
                if (Vector3.Distance(serving.item.localPosition, serving.position) < .005f &&
                    Quaternion.Angle(serving.item.localRotation, serving.rotation) < .5f) continue;
                if (!user) throw new InvalidOperationException("Serving was not returned to its moving socket.");
                if (lifted && lifted != serving.item) throw new InvalidOperationException("Multiple servings moved during one visit.");
                lifted = serving.item;
                if (tasted || Vector3.Distance(serving.item.localPosition, serving.position) < .12f) continue;
                var rig = user.GetComponentInChildren<Animator>();
                var lip = serving.item.TransformPoint(serving.lip);
                if (rig && rig.isHuman)
                    tasted = Vector3.Distance(lip, rig.GetBoneTransform(HumanBodyBones.Head).position) < .26f;
                else if (user is IslandWalkPlayer && Camera.main)
                    tasted = Vector3.Distance(lip, Camera.main.transform.position) < .55f;
            }
        }

        internal string Result => lifted && tasted ? lifted.name + " reached the mouth and returned to its socket."
            : throw new InvalidOperationException("Usage ended before a serving was raised to the mouth.");
    }
}
