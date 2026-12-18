using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// What belongs to one avatar: everything under its root except another avatar placed under it (its own
    /// <see cref="VRCAvatarDescriptor"/>, a mirror copy, a preview), which is that avatar's.
    /// </summary>
    public static class AvatarScope
    {
        /// <summary>Whether <paramref name="transform"/> is part of the avatar of <paramref name="root"/>, not of one under it.</summary>
        public static bool Of(Transform transform, Transform root)
        {
            if (transform == null || root == null || !transform.IsChildOf(root)) return false;
            for (var t = transform; t != root; t = t.parent)
                if (t.GetComponent<VRCAvatarDescriptor>() != null) return false;
            return true;
        }

        /// <summary>The <typeparamref name="T"/> components of the avatar of <paramref name="root"/>, inactive ones too.</summary>
        public static IEnumerable<T> Components<T>(Transform root) where T : Component
        {
            if (root == null) return Enumerable.Empty<T>();
            var inner = root.GetComponentsInChildren<VRCAvatarDescriptor>(true).Where(d => d.transform != root).Select(d => d.transform).ToList();
            var all = root.GetComponentsInChildren<T>(true).Where(c => c != null);
            return inner.Count == 0 ? all : all.Where(c => !inner.Any(c.transform.IsChildOf));
        }

        /// <summary>
        /// Left out of the avatar's uploads: tagged EditorOnly, or under an object that is (up to <paramref name="root"/>).
        /// VRChat's build removes it, so it brings nothing: no parameter, controller, menu or face tracking of it counts.
        /// </summary>
        public static bool LeftOut(Transform transform, Transform root)
        {
            for (var t = transform; t != null; t = t.parent)
            {
                if (t.CompareTag("EditorOnly")) return true;
                if (t == root) break;
            }
            return false;
        }

        /// <summary>What an upload of the avatar keeps of <see cref="Components{T}"/>: those not <see cref="LeftOut"/>.</summary>
        public static IEnumerable<T> Uploaded<T>(Transform root) where T : Component => Components<T>(root).Where(c => !LeftOut(c.transform, root));

        /// <summary>The components of <paramref name="type"/> an upload of the avatar keeps (see <see cref="Uploaded{T}"/>).</summary>
        public static IEnumerable<Component> Uploaded(Transform root, Type type) =>
            root == null || type == null ? Enumerable.Empty<Component>()
                : root.GetComponentsInChildren(type, true).Where(c => c != null && Of(c.transform, root) && !LeftOut(c.transform, root));
    }
}
