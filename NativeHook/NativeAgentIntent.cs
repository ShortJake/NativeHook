using System;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace NativeHook
{
    /// <summary>
    /// High-level helpers for altering native AI combat and movement intents from OnPreAiTick / OnPostAiTick.
    /// Verified against TaleWorlds.Native.dll v1.5.7.
    /// </summary>
    public static class NativeAgentIntent
    {
        public unsafe static Agent.MovementControlFlag GetNativeMovementFlags(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var ptr = agent.GetPointer();
            return ptr == UIntPtr.Zero ? 0 : *(Agent.MovementControlFlag*)(ptr + rglAgent.movement_control_flags).ToPointer();
        }

        public unsafe static void SetNativeMovementFlags(this Agent agent, Agent.MovementControlFlag flags)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var ptr = agent.GetPointer();
            if (ptr != UIntPtr.Zero)
                *(Agent.MovementControlFlag*)(ptr + rglAgent.movement_control_flags).ToPointer() = flags;
        }

        public unsafe static Agent.EventControlFlag GetNativeEventFlags(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var ptr = agent.GetPointer();
            return ptr == UIntPtr.Zero ? 0 : *(Agent.EventControlFlag*)(ptr + rglAgent.event_control_flags).ToPointer();
        }

        public unsafe static void SetNativeEventFlags(this Agent agent, Agent.EventControlFlag flags)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var ptr = agent.GetPointer();
            if (ptr != UIntPtr.Zero)
                *(Agent.EventControlFlag*)(ptr + rglAgent.event_control_flags).ToPointer() = flags;
        }

        public unsafe static Vec2 GetNativeMovementInput(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var ptr = agent.GetPointer();
            if (ptr == UIntPtr.Zero) return Vec2.Zero;
            float x = *(float*)(ptr + rglAgent.movement_input_x).ToPointer();
            float y = *(float*)(ptr + rglAgent.movement_input_y).ToPointer();
            return new Vec2(x, y);
        }

        public unsafe static void SetNativeMovementInput(this Agent agent, Vec2 input)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var ptr = agent.GetPointer();
            if (ptr != UIntPtr.Zero)
            {
                *(float*)(ptr + rglAgent.movement_input_x).ToPointer() = input.x;
                *(float*)(ptr + rglAgent.movement_input_y).ToPointer() = input.y;
            }
        }

        public static void ForceAttack(this Agent agent, Agent.MovementControlFlag attackDirectionFlag)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var flags = agent.GetNativeMovementFlags();
            flags &= ~(Agent.MovementControlFlag.AttackMask | Agent.MovementControlFlag.DefendMask);
            flags |= (attackDirectionFlag & Agent.MovementControlFlag.AttackMask);
            agent.SetNativeMovementFlags(flags);
        }

        public static void ForceDefend(this Agent agent, Agent.MovementControlFlag defendDirectionFlag)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var flags = agent.GetNativeMovementFlags();
            flags &= ~(Agent.MovementControlFlag.AttackMask | Agent.MovementControlFlag.DefendMask);
            flags |= (defendDirectionFlag & Agent.MovementControlFlag.DefendMask);
            agent.SetNativeMovementFlags(flags);
        }

        public static void ForceKick(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var moveFlags = agent.GetNativeMovementFlags();
            moveFlags &= ~(Agent.MovementControlFlag.AttackMask | Agent.MovementControlFlag.DefendMask | Agent.MovementControlFlag.DefendBlock);
            agent.SetNativeMovementFlags(moveFlags);

            var eventFlags = agent.GetNativeEventFlags();
            eventFlags |= Agent.EventControlFlag.Kick;
            agent.SetNativeEventFlags(eventFlags);
        }

        public static void ForceShieldBash(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var moveFlags = agent.GetNativeMovementFlags();
            moveFlags &= ~Agent.MovementControlFlag.AttackMask;
            moveFlags |= Agent.MovementControlFlag.DefendBlock;
            agent.SetNativeMovementFlags(moveFlags);

            var eventFlags = agent.GetNativeEventFlags();
            eventFlags |= Agent.EventControlFlag.Kick;
            agent.SetNativeEventFlags(eventFlags);
        }

        public static void ClearCombatIntent(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var moveFlags = agent.GetNativeMovementFlags();
            moveFlags &= ~(Agent.MovementControlFlag.AttackMask | Agent.MovementControlFlag.DefendMask);
            agent.SetNativeMovementFlags(moveFlags);
        }

        private static bool IsCurrentWeaponPassiveUsage(Agent agent)
        {
            var weapon = agent.WieldedWeapon;
            if (weapon.IsEmpty) return false;
            var usage = weapon.CurrentUsageItem;
            return usage != null && !string.IsNullOrEmpty(usage.ItemUsage) && MBItem.GetItemIsPassiveUsage(usage.ItemUsage);
        }

        private static bool HasPassiveUsageInWieldedWeapon(Agent agent)
        {
            var weapon = agent.WieldedWeapon;
            if (weapon.IsEmpty || weapon.Item?.Weapons == null) return false;
            for (int i = 0; i < weapon.Item.Weapons.Count; i++)
            {
                var w = weapon.Item.Weapons[i];
                if (w != null && !string.IsNullOrEmpty(w.ItemUsage) && MBItem.GetItemIsPassiveUsage(w.ItemUsage))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsInBraceStance(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            return !agent.HasMount && !agent.HasShieldCached && IsCurrentWeaponPassiveUsage(agent);
        }

        public static bool HasBraceableWieldedWeapon(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            return agent.CanPerformBraceCached && HasPassiveUsageInWieldedWeapon(agent);
        }

        public static bool ForceBrace(this Agent agent, bool stopMovement = true)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            if (!agent.HasBraceableWieldedWeapon()) return false;

            if (stopMovement)
            {
                var moveFlags = agent.GetNativeMovementFlags();
                moveFlags &= ~(Agent.MovementControlFlag.MoveMask | Agent.MovementControlFlag.AttackMask | Agent.MovementControlFlag.DefendMask);
                agent.SetNativeMovementFlags(moveFlags);
                agent.SetNativeMovementInput(Vec2.Zero);
            }

            if (!agent.IsInBraceStance())
            {
                var eventFlags = agent.GetNativeEventFlags();
                eventFlags |= Agent.EventControlFlag.ToggleAlternativeWeapon;
                agent.SetNativeEventFlags(eventFlags);
            }

            return true;
        }

        public static void ExitBrace(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            if (agent.IsInBraceStance())
            {
                var eventFlags = agent.GetNativeEventFlags();
                eventFlags |= Agent.EventControlFlag.ToggleAlternativeWeapon;
                agent.SetNativeEventFlags(eventFlags);
            }
        }

        public static bool IsInCouchedLanceStance(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            return agent.HasMount && IsCurrentWeaponPassiveUsage(agent);
        }

        public static bool HasCouchableWieldedWeapon(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            return agent.HasMount && HasPassiveUsageInWieldedWeapon(agent);
        }

        public static bool ForceCouchLance(this Agent agent, bool requireConditionsMet = true)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            if (!agent.HasCouchableWieldedWeapon()) return false;
            if (requireConditionsMet && !agent.IsPassiveUsageConditionsAreMet) return false;

            if (!agent.IsInCouchedLanceStance())
            {
                var eventFlags = agent.GetNativeEventFlags();
                eventFlags |= Agent.EventControlFlag.ToggleAlternativeWeapon;
                agent.SetNativeEventFlags(eventFlags);
            }

            return true;
        }

        public static void ExitCouchedLance(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            if (agent.IsInCouchedLanceStance())
            {
                var eventFlags = agent.GetNativeEventFlags();
                eventFlags |= Agent.EventControlFlag.ToggleAlternativeWeapon;
                agent.SetNativeEventFlags(eventFlags);
            }
        }
    }
}
