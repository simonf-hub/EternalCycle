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

        public GodKind? Blessing { get; private set; }
        public float Cooldown => Owner.EquippedLoadout == null
            ? 0f : Mathf.Max(0f, Owner.EquippedLoadout.ActiveReadyAt - Owner.Session.Now);
        internal bool IsReady => Owner.Session.Trial == TrialLevel.Arena
            ? Blessing.HasValue
            : Owner.EquippedLoadout is { ActiveKind: not ActiveKind.None } && Cooldown <= 0f;

        internal void GrantBlessing(GodKind kind) => Blessing = kind;

        public void TryActivateActive()
        {
            if (!Owner.CanAct || Owner.Status.Frozen || !IsReady) return;

            if (Owner.Session.Trial == TrialLevel.Arena)
            {
                GodKind kind = Blessing.Value;
                Blessing = null;
                GodPickup.ApplyPowerUp(kind, Owner, Owner.Session.transform);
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
