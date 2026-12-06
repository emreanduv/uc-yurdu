using UnityEngine;

namespace UcYurdu
{
    // A character on the field: the bey (hero), an akıncı ally, an archer on a tower, or a raider.
    public class Unit : MonoBehaviour
    {
        public string kind;
        public float hp, maxHp, speed, dmg, cd, radius = 0.45f;
        public int coins, pathIdx, wp, id;
        public bool dead, attacking;
        public float deadT, flashT, yaw;
        public Animator anim;
        public Unit home;           // allies: the camp that spawned them (unused for others)
        public Placed homeB;
        Transform hand, offHand, weapon;
        bool bow;
        Transform bar, barFill;

        public void Setup(string look, float scale, bool withBow, bool withSword)
        {
            var prefab = Resources.Load<GameObject>("Chars/" + look);
            if (prefab != null)
            {
                var model = Instantiate(prefab, transform);
                model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one * scale;
                anim = model.GetComponent<Animator>(); if (anim == null) anim = model.GetComponentInChildren<Animator>();
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (anim != null && anim.isHuman)
            {
                hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                offHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            }
            bow = withBow;
            if (withBow) { weapon = Art.Bow(transform).transform; weapon.localScale = Vector3.one * scale; }
            else if (withSword) { weapon = Art.Sword(transform).transform; weapon.localScale = Vector3.one * scale; }
        }

        public void AddBar(float height)
        {
            bar = new GameObject("hpbar").transform; bar.SetParent(transform, false); bar.localPosition = Vector3.up * height;
            bar.gameObject.AddComponent<Billboard>();
            var q = Art.Cached("barq", () => Billboard.QuadMesh());
            var bg = Art.Part(bar, q, Art.Tint("PadFill", new Color(0, 0, 0, 0.6f)), Vector3.zero, default, false); bg.transform.localScale = new Vector3(0.9f, 0.13f, 1);
            barFill = new GameObject("fill").transform; barFill.SetParent(bar, false); barFill.localPosition = new Vector3(0, 0, -0.01f);
            var f = Art.Part(barFill, q, Art.Tint("PadFill", new Color(0.9f, 0.25f, 0.18f, 0.95f)), new Vector3(0.43f, 0, 0), default, false);
            f.transform.localScale = new Vector3(0.86f, 0.09f, 1);
            barFill.localPosition = new Vector3(-0.43f, 0, -0.01f);
            bar.gameObject.SetActive(false);
        }

        public void Animate(float spd, float dt)
        {
            if (anim != null && anim.runtimeAnimatorController != null) anim.SetFloat("Speed", spd, 0.12f, dt);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (bar != null)
            {
                bool show = !dead && hp < maxHp;
                if (bar.gameObject.activeSelf != show) bar.gameObject.SetActive(show);
                if (show) barFill.localScale = new Vector3(Mathf.Clamp01(hp / maxHp), 1, 1);
            }
        }

        public void Trigger(string t) { if (anim != null && anim.runtimeAnimatorController != null) anim.SetTrigger(t); }

        public void FaceTo(Vector3 p) { var d = p - transform.position; d.y = 0; if (d.sqrMagnitude > 0.0001f) yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }

        void LateUpdate()
        {
            if (weapon == null) return;
            if (dead) { weapon.gameObject.SetActive(false); return; }
            var h = bow ? offHand : hand;
            if (h != null)
            {
                weapon.position = h.position;
                weapon.rotation = bow ? Quaternion.LookRotation(transform.forward, Vector3.up) : h.rotation * Quaternion.Euler(0, 90, 0);
            }
        }

        public void Die()
        {
            if (dead) return;
            dead = true; deadT = 0;
            if (anim != null && anim.runtimeAnimatorController != null) { anim.SetLayerWeight(1, 0); anim.SetBool("Dead", true); }
        }
    }
}
