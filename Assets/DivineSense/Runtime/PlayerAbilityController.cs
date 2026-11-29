using System;
using UnityEngine;

namespace DivineSense
{
    public sealed class PlayerAbilityController : MonoBehaviour
    {
        public PlayerContext Owner;
        public SightAbility Sight;
        public SoundAbility Sound;

        public event Action<ActiveKind> Activated;
        internal event Action Cast;
        internal event Action<PlayerContext, GodKind> BlessingGranted;

        internal LevelZeroBlessings TutorialBlessings { get; set; }
        public GodKind? Blessing { get; private set; }
        public float Cooldown => Owner.EquippedLoadout == null
            ? 0f : Mathf.Max(0f, Owner.EquippedLoadout.ActiveReadyAt - Owner.Session.Now);
        private bool UsesBlessings => Owner.Session.Trial == TrialLevel.Arena || TutorialBlessings;
        internal bool IsReady => UsesBlessings
            ? Blessing.HasValue
            : Owner.EquippedLoadout is { ActiveKind: not ActiveKind.None } && Cooldown <= 0f;

        internal void GrantBlessing(GodKind kind)
        {
            Blessing = kind;
            BlessingGranted?.Invoke(Owner, kind);
        }

        internal void ClearBlessing() => Blessing = null;

        public void TryActivateActive()
        {
            if (!Owner.CanAct || Owner.Status.Frozen) return;
            if (!IsReady)
            {
                if (TutorialBlessings)
                    TutorialBlessings.TryAcquire(Owner);
                return;
            }

            if (UsesBlessings)
            {
                GodKind kind = Blessing.Value;
                ClearBlessing();
                Transform effectsRoot = TutorialBlessings ? TutorialBlessings.EffectsRoot : Owner.Session.transform;
                GodPickup.ApplyPowerUp(kind, Owner, effectsRoot);
            }
            else
            {
                RuntimeLoadout loadout = Owner.EquippedLoadout;
                if (loadout.ActiveKind == ActiveKind.Sight)
                {
                    loadout.ActiveReadyAt = Owner.Session.Now + Owner.Settings.SightCooldown;
                    Sight.Activate(Owner);
                }
                else
                {
                    loadout.ActiveReadyAt = Owner.Session.Now + Owner.Settings.SoundCooldown;
                    Sound.Activate(Owner);
                }

                Activated?.Invoke(loadout.ActiveKind);
            }

            Cast?.Invoke();
        }
    }
}
