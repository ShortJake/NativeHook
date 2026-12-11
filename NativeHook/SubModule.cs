using System.Runtime.InteropServices;
using System;
using TaleWorlds.MountAndBlade;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using TaleWorlds.DotNet;
using TaleWorlds.Library;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;

namespace NativeHook
{
    public class NativeHookSubModule : MBSubModuleBase
    {
        private bool _initialized;
        private Color ErrorColor;
        private static NativeHookConfiguration Config;
        public static IntPtr NativeDLLAddr;
        private static int NativeDLLSize;
        // Prevent GC'ing of delegates
        private static List<Delegate> CallbackDelegates;
        // Returns the managed object that corresponds to this ID. ID is at an offset of 0x18 for agents
        private static MethodBase GetManagedObjWithId;

        [DllImport("NativeHookUnmanaged.dll")]
        private static extern void NH_SetErrorMessageCallback(IntPtr delegatePointer);
        [DllImport("NativeHookUnmanaged.dll")]
        private static extern void NH_Initialize(IntPtr nativeDllAddress, IntPtr nativeDllSize, NativeHookConfiguration configs);
        [DllImport("NativeHookUnmanaged.dll")]
        private static extern void NH_FillCallbacks(MethodCallbackAddressStruct sigHolder);
        [DllImport("NativeHookUnmanaged.dll")]
        private static extern void NH_SetAiChangedIntentFilter(uint mask);
        private static bool _nativeCallbacksInitialized;
        //private static extern void NH_FillCallbacks(IntPtr postAiTick, IntPtr postAgentTick, IntPtr afterUpdateDynamicsFlags, IntPtr onAnimTreeTick);
        [DllImport("NativeHookUnmanaged.dll")]
        private static extern void NH_Cleanup();
        [DllImport("NativeHookUnmanaged.dll")]
        private static extern IntPtr NH_ManagedScanForFirst(IntPtr baseAddress, UIntPtr bufferSize, [MarshalAs(UnmanagedType.LPStr)] string signature, [MarshalAs(UnmanagedType.LPStr)] string errorMsgName);

#if DEBUG
        [DllImport("NativeHookUnmanaged.dll")]
        private static extern void NH_FillDebugMethodCallback(IntPtr debugMethod);
#endif

        public override void OnInitialState()
        {
            if (_initialized) return;
            TaleWorlds.Library.Debug.Print($"[NativeHook] OnInitialState: Config={Config}, NativeDLLAddr=0x{NativeDLLAddr.ToInt64():X}, Size={NativeDLLSize}");
            FillNativeCallbacks();
            NH_Initialize(NativeDLLAddr, new IntPtr(NativeDLLSize), Config);
            var bufferSize = new UIntPtr(Convert.ToUInt64(NativeDLLSize));
#if Editor
            //UnkownBoneMatrixFrameBuffer = NativeDLLAddr + 0x1725990;
            Agent_SetAnimSystemAddr = NH_ManagedScanForFirst(NativeDLLAddr, bufferSize, "48 89 5c [..100...] ? 48 89 74 [..100...] ? 57 48 83 ec ? 48 8b d9 33 [11......] 48 8b [10001...]", "Agent_SetAnimSystemAddr");
            rglSkeletonAnim_SetEntitialQuatAddr = NH_ManagedScanForFirst(NativeDLLAddr, bufferSize, "48 89 5c [..100...] ? 48 89 6c [..100...] ? 48 89 74 [..100...] ? 57 48 83 ec ? 49 8b e9 49 8b f0", "rglSkeletonAnim_SetEntitialQuat");
            rglSkeleton_SetBoneScaleAddr = NH_ManagedScanForFirst(NativeDLLAddr, bufferSize, "48 89 5c 24 08 48 89 74 24 10 57 48 83 ec 70 48 8b d9 49 8b f8 48 8b [10001...]", "rglSkeleton_SetBoneScaleDelegate");
#else
            //UnkownBoneMatrixFrameBuffer = NativeDLLAddr + 0xc86890;
            Agent_SetAnimSystemAddr = NH_ManagedScanForFirst(NativeDLLAddr, bufferSize, "48 89 5c [..100...] ? 48 89 74 [..100...] ? 57 48 83 ec ? 48 8b d9 33 [11......] 48 8b [10001...]", "Agent_SetAnimSystemAddr");
            rglSkeletonAnim_SetEntitialQuatAddr = NH_ManagedScanForFirst(NativeDLLAddr, bufferSize, "48 89 5c [..100...] ? 48 89 74 [..100...] ? 57 48 83 ec ? 48 8b d9 48 0f be f2", "rglSkeletonAnim_SetInEntitialQuat");
            rglSkeleton_SetBoneScaleAddr = NH_ManagedScanForFirst(NativeDLLAddr, bufferSize, "4c 8b dc 48 81 ec a8 00 00 00 48 8b 81 d8 00 00 00", "rglSkeleton_SetBoneScaleDelegate");
#endif
            if (Agent_SetAnimSystemAddr != IntPtr.Zero) call_Agent_SetAnimSystem = Marshal.GetDelegateForFunctionPointer<Agent_SetAnimSystemDelegate>(Agent_SetAnimSystemAddr);
            if (rglSkeletonAnim_SetEntitialQuatAddr != IntPtr.Zero) call_rglSkeletonAnim_SetEntitialQuat = Marshal.GetDelegateForFunctionPointer<rglSkeletonAnim_SetEntitialQuatDelegate>(rglSkeletonAnim_SetEntitialQuatAddr);
            if (rglSkeleton_SetBoneScaleAddr != IntPtr.Zero) call_rglSkeleton_SetBoneScale = Marshal.GetDelegateForFunctionPointer<rglSkeleton_SetBoneScaleDelegate>(rglSkeleton_SetBoneScaleAddr);
            _initialized = true;
        }
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            ErrorColor = new Color(1f, 0.2f, 0.15f);
            CallbackDelegates = new List<Delegate>();
            var showErrorMsg = new ShowErrorMessageDelegate(ShowErrorMessage);
            NH_SetErrorMessageCallback(Marshal.GetFunctionPointerForDelegate(showErrorMsg));
            CallbackDelegates.Add(showErrorMsg);

            Config = 0;
            var proc = Process.GetCurrentProcess();
            foreach (ProcessModule module in proc.Modules)
            {
                if (module.ModuleName != "TaleWorlds.Native.dll") continue;
                NativeDLLAddr = module.BaseAddress;
                NativeDLLSize = module.ModuleMemorySize;
                break;
            }
            if (NativeDLLAddr == IntPtr.Zero)
            {
                ShowErrorMessage("Could not find TaleWorlds.Native.dll");
                return;
            }

            GetManagedObjWithId = AccessTools.Method(typeof(DotNetObject), "GetManagedObjectWithId", new Type[] { typeof(int) });
        }

        public static void SetConfiguration(NativeHookConfiguration newConfig)
        {
            Config |= newConfig;
        }

        protected override void OnSubModuleUnloaded()
        {
            base.OnSubModuleUnloaded();
            NH_Cleanup();
        }

#if DEBUG
        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            mission.AddMissionBehavior(new DebugLogic());
        }
#endif

        private void FillNativeCallbacks()
        {
            var onPostAiTick = new Callback_OnPostAiTickDelegate(Callback_OnPostAiTick);
            CallbackDelegates.Add(onPostAiTick);
            var onPreAiTick = new Callback_OnPreAiTickDelegate(Callback_OnPreAiTick);
            CallbackDelegates.Add(onPreAiTick);
            var onAiChangedIntent = new Callback_OnAiChangedIntentDelegate(Callback_OnAiChangedIntent);
            CallbackDelegates.Add(onAiChangedIntent);
            var onPostAgentTick = new Callback_OnPostAgentTickDelegate(Callback_OnPostAgentTick);
            CallbackDelegates.Add(onPostAgentTick);
            var onPreAgentTick = new Callback_OnPreAgentTickDelegate(Callback_OnPreAgentTick);
            CallbackDelegates.Add(onPreAgentTick);
            var afterUpdateDynamicsFlags = new Callback_AfterUpdateDynamicsFlagsDelegate(Callback_AfterUpdateDynamicsFlags);
            CallbackDelegates.Add(afterUpdateDynamicsFlags);
            var onPreAgentPhysicsStep = new Callback_OnPreAgentPhysicsStepDelegate(Callback_OnPreAgentPhysicsStep);
            CallbackDelegates.Add(onPreAgentPhysicsStep);
            var onPostAgentPhysicsStep = new Callback_OnPostAgentPhysicsStepDelegate(Callback_OnPostAgentPhysicsStep);
            CallbackDelegates.Add(onPostAgentPhysicsStep);
            var onAnimTreeTick = new Callback_OnAnimTreeTickDelegate(Callback_OnAnimTreeTick);
            CallbackDelegates.Add(onAnimTreeTick);
            var animGetEntitialQuat = new Callback_AnimGetEntitialQuatDelegate(Callback_AnimGetEntitialQuat);
            CallbackDelegates.Add(animGetEntitialQuat);
            var animSysGetBlendedAnimStruct = new Callback_AnimSysGetBlendedAnimStructDelegate(Callback_AnimSysGetBlendedAnimStruct);
            CallbackDelegates.Add(animSysGetBlendedAnimStruct);
            var sigHolder = new MethodCallbackAddressStruct
            {
                OnPostAiTick = Marshal.GetFunctionPointerForDelegate(onPostAiTick),
                OnPostAgentTick = Marshal.GetFunctionPointerForDelegate(onPostAgentTick),
                AfterUpdateDynamicsFlags = Marshal.GetFunctionPointerForDelegate(afterUpdateDynamicsFlags),
                OnAnimTreeTick = Marshal.GetFunctionPointerForDelegate(onAnimTreeTick),
                AnimGetEntitialQuat = Marshal.GetFunctionPointerForDelegate(animGetEntitialQuat),
                AnimSysGetBlendedAnimStruct = Marshal.GetFunctionPointerForDelegate(animSysGetBlendedAnimStruct),
                OnPreAiTick = Marshal.GetFunctionPointerForDelegate(onPreAiTick),
                OnPreAgentTick = Marshal.GetFunctionPointerForDelegate(onPreAgentTick),
                OnAiChangedIntent = Marshal.GetFunctionPointerForDelegate(onAiChangedIntent),
                OnPreAgentPhysicsStep = Marshal.GetFunctionPointerForDelegate(onPreAgentPhysicsStep),
                OnPostAgentPhysicsStep = Marshal.GetFunctionPointerForDelegate(onPostAgentPhysicsStep)
            };
            NH_FillCallbacks(sigHolder);
            _nativeCallbacksInitialized = true;
            PushAiChangedIntentFilterToNative();
#if DEBUG

            var debugMethod = new Callback_DebugMethodDelegate(Callback_DebugMethod);
            CallbackDelegates.Add(debugMethod);
            NH_FillDebugMethodCallback(Marshal.GetFunctionPointerForDelegate(debugMethod));
#endif
        }

        public static IntPtr UnkownBoneMatrixFrameBuffer;

        #region AI Tick
        public delegate void OnPreAiTickDelegate(Agent agent, float dt, ref bool skipOriginal);
        public static event OnPreAiTickDelegate OnPreAiTick;

        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool Callback_OnPreAiTickDelegate(int agentObjIndex, float dt);
        static private bool Callback_OnPreAiTick(int agentObjIndex, float dt)
        {
            var ev = OnPreAiTick;
            if (Mission.Current == null || ev == null) return true;
            var agentObj = GetManagedObjWithId.Invoke(null, new object[] { agentObjIndex }) as Agent;
            if (agentObj == null) return true;
            bool skipOriginal = false;
            ev(agentObj, dt, ref skipOriginal);
            return !skipOriginal;
        }

        public delegate void OnPostAiTickDelegate(Agent agent, float dt);
        public static event OnPostAiTickDelegate OnPostAiTick;

        private delegate void Callback_OnPostAiTickDelegate(int agentObjIndex, float dt);
        private static bool _loggedFirstPostAiTick;
        static private void Callback_OnPostAiTick(int agentObjIndex, float dt)
        {
            var ev = OnPostAiTick;
            if (Mission.Current == null || ev == null) return;
            var agentObj = GetManagedObjWithId.Invoke(null, new object[] { agentObjIndex }) as Agent;
            if (!_loggedFirstPostAiTick)
            {
                _loggedFirstPostAiTick = true;
                TaleWorlds.Library.Debug.Print($"[NativeHook] First Callback_OnPostAiTick: objId={agentObjIndex}, agentObj={(agentObj != null ? agentObj.Name : "NULL")}, subscribers=True");
            }
            if (agentObj == null) return;
            ev(agentObj, dt);
        }

        [Flags]
        public enum AiIntentChangeType : uint
        {
            None = 0,
            EventFlags = 1 << 0,
            Movement = 1 << 1,
            Attack = 1 << 2,
            Defend = 1 << 3,
            OtherMove = 1 << 4,
            AiState = 1 << 5,
            Target = 1 << 6,
            AttackStarted = 1 << 7,
            DefendStarted = 1 << 8,
            All = EventFlags | Movement | Attack | Defend | OtherMove | AiState | Target | AttackStarted | DefendStarted
        }

        public delegate void OnAiChangedIntentDelegate(
            Agent agent,
            AiIntentChangeType changeType,
            Agent.EventControlFlag oldEventFlags,
            Agent.EventControlFlag newEventFlags,
            Agent.MovementControlFlag oldMovementFlags,
            Agent.MovementControlFlag newMovementFlags,
            int oldAiState,
            int newAiState,
            int oldTargetAgentIndex,
            int newTargetAgentIndex,
            float dt);

        private struct IntentSubscription
        {
            public AiIntentChangeType Filter;
            public OnAiChangedIntentDelegate Handler;
        }

        private static readonly object _intentSubLock = new object();
        private static volatile IntentSubscription[] _intentSubscriptions = Array.Empty<IntentSubscription>();
        private static uint _currentIntentFilterMask;

        public static event OnAiChangedIntentDelegate OnAiChangedIntent
        {
            add => SubscribeAiChangedIntent(AiIntentChangeType.All, value);
            remove => UnsubscribeAiChangedIntent(AiIntentChangeType.All, value);
        }

        public static void SubscribeAiChangedIntent(AiIntentChangeType filter, OnAiChangedIntentDelegate handler)
        {
            if (handler == null || filter == AiIntentChangeType.None) return;
            lock (_intentSubLock)
            {
                var current = _intentSubscriptions;
                var next = new IntentSubscription[current.Length + 1];
                Array.Copy(current, next, current.Length);
                next[current.Length] = new IntentSubscription { Filter = filter, Handler = handler };
                _intentSubscriptions = next;
                RecomputeIntentFilterLocked();
            }
        }

        public static void UnsubscribeAiChangedIntent(AiIntentChangeType filter, OnAiChangedIntentDelegate handler)
        {
            if (handler == null) return;
            lock (_intentSubLock)
            {
                var current = _intentSubscriptions;
                int removeIdx = -1;
                for (int i = current.Length - 1; i >= 0; i--)
                {
                    if (current[i].Handler == handler && current[i].Filter == filter)
                    {
                        removeIdx = i;
                        break;
                    }
                }
                if (removeIdx < 0) return;

                var next = new IntentSubscription[current.Length - 1];
                if (removeIdx > 0) Array.Copy(current, 0, next, 0, removeIdx);
                if (removeIdx < current.Length - 1) Array.Copy(current, removeIdx + 1, next, removeIdx, current.Length - removeIdx - 1);
                _intentSubscriptions = next;
                RecomputeIntentFilterLocked();
            }
        }

        public static void UnsubscribeAiChangedIntent(OnAiChangedIntentDelegate handler)
        {
            if (handler == null) return;
            lock (_intentSubLock)
            {
                var current = _intentSubscriptions;
                var list = new List<IntentSubscription>(current.Length);
                for (int i = 0; i < current.Length; i++)
                {
                    if (current[i].Handler != handler)
                        list.Add(current[i]);
                }
                if (list.Count == current.Length) return;
                _intentSubscriptions = list.ToArray();
                RecomputeIntentFilterLocked();
            }
        }

        private static void RecomputeIntentFilterLocked()
        {
            uint mask = 0;
            var subs = _intentSubscriptions;
            for (int i = 0; i < subs.Length; i++)
            {
                mask |= (uint)subs[i].Filter;
            }
            _currentIntentFilterMask = mask;
            PushAiChangedIntentFilterToNative();
        }

        private static void PushAiChangedIntentFilterToNative()
        {
            if (_nativeCallbacksInitialized)
            {
                NH_SetAiChangedIntentFilter(_currentIntentFilterMask);
            }
        }

        private delegate void Callback_OnAiChangedIntentDelegate(
            int agentObjIndex,
            uint changeType,
            uint oldEventFlags,
            uint newEventFlags,
            uint oldMovementFlags,
            uint newMovementFlags,
            int oldAiState,
            int newAiState,
            int oldTargetAgentIndex,
            int newTargetAgentIndex,
            float dt);
        static private void Callback_OnAiChangedIntent(
            int agentObjIndex,
            uint changeType,
            uint oldEventFlags,
            uint newEventFlags,
            uint oldMovementFlags,
            uint newMovementFlags,
            int oldAiState,
            int newAiState,
            int oldTargetAgentIndex,
            int newTargetAgentIndex,
            float dt)
        {
            var subs = _intentSubscriptions;
            if (Mission.Current == null || subs.Length == 0) return;
            var agentObj = GetManagedObjWithId.Invoke(null, new object[] { agentObjIndex }) as Agent;
            if (agentObj == null) return;
            var changeFlags = (AiIntentChangeType)changeType;
            var oldEv = (Agent.EventControlFlag)oldEventFlags;
            var newEv = (Agent.EventControlFlag)newEventFlags;
            var oldMove = (Agent.MovementControlFlag)oldMovementFlags;
            var newMove = (Agent.MovementControlFlag)newMovementFlags;
            for (int i = 0; i < subs.Length; i++)
            {
                if ((changeFlags & subs[i].Filter) != 0)
                {
                    subs[i].Handler(
                        agentObj,
                        changeFlags,
                        oldEv,
                        newEv,
                        oldMove,
                        newMove,
                        oldAiState,
                        newAiState,
                        oldTargetAgentIndex,
                        newTargetAgentIndex,
                        dt);
                }
            }
        }
        #endregion

        #region Agent Tick
        public delegate void OnPreAgentTickDelegate(Agent agent, float dt, ref bool skipOriginal);
        public static event OnPreAgentTickDelegate OnPreAgentTick;

        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool Callback_OnPreAgentTickDelegate(int agentObjIndex, float dt);
        static private bool Callback_OnPreAgentTick(int agentObjIndex, float dt)
        {
            var ev = OnPreAgentTick;
            if (Mission.Current == null || ev == null) return true;
            var agentObj = GetManagedObjWithId.Invoke(null, new object[] { agentObjIndex }) as Agent;
            if (agentObj == null) return true;
            bool skipOriginal = false;
            ev(agentObj, dt, ref skipOriginal);
            return !skipOriginal;
        }

        public delegate void OnPostAgentTickDelegate(Agent agent, float dt);
        public static event OnPostAgentTickDelegate OnPostAgentTick;
        private delegate void Callback_OnPostAgentTickDelegate(int agentObjIndex, float dt);
        static private void Callback_OnPostAgentTick(int agentObjIndex, float dt)
        {
            var agentObj = GetManagedObjWithId.Invoke(null, new object[] { agentObjIndex }) as Agent;
            // Copying event to a local variable prevents a race condition when another thread unsubscribes from event
            var ev = OnPostAgentTick;
            if (Mission.Current == null || agentObj == null || ev == null) return;
            ev(agentObj, dt);
        }
        #endregion

        #region Agent Set Animation System
        private static IntPtr Agent_SetAnimSystemAddr;
        [UnmanagedFunctionPointer(CallingConvention.ThisCall, SetLastError = true)]
        public delegate void Agent_SetAnimSystemDelegate(UIntPtr agent, UIntPtr newAnimSystem);
        public static Agent_SetAnimSystemDelegate call_Agent_SetAnimSystem;
        #endregion

        #region Agent Movement And Dynamics Update Flags
        public delegate void AfterUpdateDynamicsFlagsDelegate(Agent agent, float dt, AgentDynamicsFlags oldFlags, AgentDynamicsFlags newFlags);
        public static event AfterUpdateDynamicsFlagsDelegate AfterUpdateDynamicsFlags;
        private delegate void Callback_AfterUpdateDynamicsFlagsDelegate(int agentIndex, float dt, AgentDynamicsFlags oldFlags, AgentDynamicsFlags newFlags);
        static private void Callback_AfterUpdateDynamicsFlags(int agentIndex, float dt, AgentDynamicsFlags oldFlags, AgentDynamicsFlags newFlags)
        {
            // Copying event to a local variable prevents a race condition when another thread unsubscribes from event
            var ev = AfterUpdateDynamicsFlags;
            if (Mission.Current != null && ev != null)
            {
                var agent = Mission.Current.FindAgentWithIndex(agentIndex);
                if (agent == null) return;
                ev(agent, dt, oldFlags, newFlags);
            }
        }
        #endregion

        #region Agent Physics Step
        private static bool _loggedFirstPhysicsStep;
        public delegate void OnPreAgentPhysicsStepDelegate(Agent agent, float dt, AgentPhysicsRecord record, ref bool skipOriginal);
        public static event OnPreAgentPhysicsStepDelegate OnPreAgentPhysicsStep;

        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool Callback_OnPreAgentPhysicsStepDelegate(int agentIndex, float dt, IntPtr dynamicsSystemPtr, IntPtr agentRecordPtr);
        static private bool Callback_OnPreAgentPhysicsStep(int agentIndex, float dt, IntPtr dynamicsSystemPtr, IntPtr agentRecordPtr)
        {
            var ev = OnPreAgentPhysicsStep;
            if (Mission.Current == null || ev == null) return true;
            var agent = Mission.Current.FindAgentWithIndex(agentIndex);
            if (!_loggedFirstPhysicsStep)
            {
                _loggedFirstPhysicsStep = true;
                TaleWorlds.Library.Debug.Print($"[NativeHook] First Callback_OnPreAgentPhysicsStep: agentIndex={agentIndex}, agent={(agent != null ? agent.Name : "NULL")}");
            }
            if (agent == null) return true;
            bool skipOriginal = false;
            ev(agent, dt, new AgentPhysicsRecord(agentRecordPtr), ref skipOriginal);
            return !skipOriginal;
        }

        public delegate void OnPostAgentPhysicsStepDelegate(Agent agent, float dt, AgentPhysicsRecord record);
        public static event OnPostAgentPhysicsStepDelegate OnPostAgentPhysicsStep;

        private delegate void Callback_OnPostAgentPhysicsStepDelegate(int agentIndex, float dt, IntPtr dynamicsSystemPtr, IntPtr agentRecordPtr);
        static private void Callback_OnPostAgentPhysicsStep(int agentIndex, float dt, IntPtr dynamicsSystemPtr, IntPtr agentRecordPtr)
        {
            var ev = OnPostAgentPhysicsStep;
            if (Mission.Current == null || ev == null) return;
            var agent = Mission.Current.FindAgentWithIndex(agentIndex);
            if (agent == null) return;
            ev(agent, dt, new AgentPhysicsRecord(agentRecordPtr));
        }
        #endregion

        #region Anim Tree Tick
        public delegate void OnAnimTreeTickDelegate(Skeleton skeleton, byte lastBoneIndex, ref MatrixFrame[] cachedMatrixFrame);
        public static event OnAnimTreeTickDelegate OnAnimTreeTick;
        private delegate void Callback_OnAnimTreeTickDelegate(IntPtr animTreePtr, IntPtr skeletonPtr, byte lastBoneIndex, [In, Out, MarshalAs(UnmanagedType.LPArray, SizeConst = 4)] IntPtr[] cachedMatrixFramePtrsArray);
        unsafe static private void Callback_OnAnimTreeTick(IntPtr animTreePtr, IntPtr skeletonPtr, byte lastBoneIndex, [In, Out, MarshalAs(UnmanagedType.LPArray, SizeConst = 4)] IntPtr[] cachedMatrixFramePtrsArray)
        {
            var ev = OnAnimTreeTick;
            if (ev != null)
            {
                //ev(null, lastBoneIndex, ref cachedMatrixFrameArray);
            }
            /*var unsginedSkeletonPtr = new UIntPtr(skeletonPtr.ToPointer());

            var IManaged = AccessTools.Field("TaleWorlds.DotNet.LibraryApplicationInterface:IManaged").GetValue(null);
            var DecreaseReferenceCount = AccessTools.Method("TaleWorlds.DotNet.IManaged:DecreaseReferenceCount");

            if (IManaged == null || DecreaseReferenceCount == null) return;

            var skeleton = (Skeleton)AccessTools.Constructor(typeof(Skeleton), new Type[] { typeof(UIntPtr) })?.Invoke(new object[] { unsginedSkeletonPtr });
            if (skeleton == null) return;

            DecreaseReferenceCount.Invoke(IManaged, new object[] { unsginedSkeletonPtr });
            // Copying event to a local variable prevents a race condition when another thread unsubscribes from event
            var ev = OnAnimTreeTick;
            if (ev != null)
            {
                var cachedMatrixFrame = *(MatrixFrame*)cachedMatrixFramePtr.ToPointer();
                ev(skeleton, boneIndex, ref cachedMatrixFrame);
            }
            */
        }
        #endregion

        #region Anim Get Entitial Quat 
        private delegate void Callback_AnimGetEntitialQuatDelegate(IntPtr animPtr, IntPtr skeletonModelPtr, sbyte boneIndex);
        unsafe static private void Callback_AnimGetEntitialQuat(IntPtr animPtr, IntPtr skeletonModelPtr, sbyte boneIndex)
        {
            return;
            /*var outQuat = rglSkeletonAnimStruct.GetOutQuat(animPtr, boneIndex);
            var off = DebugLogic.FindOffsetInMemory<ulong>(0x000000f006df6880, 0x400, 0x000005bf61420900, true);
            //if (outQuat.IsUnit) return;

            var parentIndex = *(sbyte*)(skeletonModelPtr + rglSkeletonModel.bone_parents + boneIndex).ToPointer();
            var parentQuat = Quaternion.Identity;
            var parentPastTrans = BoneTransformation.Identity;
            var modelBonesArray = (byte*)(*(ulong*)(skeletonModelPtr + rglSkeletonModel.bones_array).ToPointer());
            var skeleton = *(ulong*)(animPtr - 0x3e0).ToPointer();
            if (skeleton == 0x0) return;
            var skeletonBonesArray = *(ulong*)(skeleton + rglSkeleton.bones);
            return;
            if (parentIndex > -1)
            {
                parentQuat = rglSkeletonAnimStruct.GetOutEntitialQuat(animPtr, parentIndex);
                if (!parentQuat.IsUnit)
                {
                    Callback_AnimGetEntitialQuat(animPtr, skeletonModelPtr, parentIndex);
                    parentQuat = rglSkeletonAnimStruct.GetOutEntitialQuat(animPtr, parentIndex);
                }
                parentPastTrans = *(BoneTransformation*)(skeletonBonesArray + (uint)parentIndex * rglBoneStruct.size + rglBoneStruct.transformation);
            }
            var pastTrans = *(BoneTransformation*)(skeletonBonesArray + (uint)boneIndex * rglBoneStruct.size + rglBoneStruct.transformation);
            var pastLocalQuat = parentPastTrans.q.TransformToLocal(pastTrans.q);
            if (!pastLocalQuat.IsUnit)
            {
   
                var localRestFrame = *(MatrixFrame*)(modelBonesArray + boneIndex * rglBoneModelStruct.size + rglBoneModelStruct.local_rest_frame);
                var newInQuat = localRestFrame.rotation.ToQuaternion();
                newInQuat = parentQuat.TransformToParent(newInQuat);
                rglSkeletonAnimStruct.SetOutQuat(animPtr, boneIndex, newInQuat, skeletonModelPtr);
            }
            else
            {
                pastLocalQuat = parentQuat.TransformToParent(pastLocalQuat);
                rglSkeletonAnimStruct.SetOutQuat(animPtr, boneIndex, pastLocalQuat, skeletonModelPtr);
            }*/
        }
        #endregion
        
        #region Anim Set Entitial Quaternion
        private static IntPtr rglSkeletonAnim_SetEntitialQuatAddr;
        [UnmanagedFunctionPointer(CallingConvention.ThisCall, SetLastError = true)]
        public delegate void rglSkeletonAnim_SetEntitialQuatDelegate(IntPtr rglSkeletonAnim, sbyte boneIndex, Quaternion newEntitialQuat, IntPtr skeletonModel);
        public static rglSkeletonAnim_SetEntitialQuatDelegate call_rglSkeletonAnim_SetEntitialQuat;
        #endregion

        #region Anim System Get Blended Anim Struct
        private delegate void Callback_AnimSysGetBlendedAnimStructDelegate(IntPtr skeletonPtr, IntPtr outAnimStructPtr);
        unsafe static private void Callback_AnimSysGetBlendedAnimStruct(IntPtr skeletonPtr, IntPtr outAnimStructPtr)
        {
            var boneCount = *(byte*)(outAnimStructPtr + rglSkeletonAnimStruct.bone_count).ToPointer();
            if (boneCount > 64) boneCount = 64;
            var skeletonModelPtr = *(long*)(skeletonPtr + rglSkeleton.skeleton_model).ToPointer();
            var modelBonesArray = (sbyte*)(*(ulong*)(skeletonModelPtr + rglSkeletonModel.bones_array));
            var skeletonBonesArray = *(ulong*)(skeletonPtr + rglSkeleton.bones).ToPointer();
            for (sbyte i = 0; i < boneCount; i++)
            {
                var outQuat = rglSkeletonAnimStruct.GetOutQuat(outAnimStructPtr, i);
                if (outQuat.IsUnit) continue;
                var parentQuat = Quaternion.Identity;
                var parentPastTrans = BoneTransformation.Identity;
                var parentIndex = *(sbyte*)(skeletonModelPtr + rglSkeletonModel.bone_parents + (uint)i);
                if (parentIndex > -1)
                {
                    parentQuat = rglSkeletonAnimStruct.GetOutEntitialQuat(outAnimStructPtr, parentIndex);
                    parentPastTrans = *(BoneTransformation*)(skeletonBonesArray + (uint)parentIndex * rglBoneStruct.size + rglBoneStruct.transformation);
                }
                var pastTrans = *(BoneTransformation*)(skeletonBonesArray + (uint)i * rglBoneStruct.size + rglBoneStruct.transformation);
                var pastLocalQuat = parentPastTrans.q.TransformToLocal(pastTrans.q);
                if (!pastLocalQuat.IsUnit)
                {

                    var localRestFrame = *(MatrixFrame*)(modelBonesArray + i * rglBoneModelStruct.size + rglBoneModelStruct.local_rest_frame);
                    var newInQuat = localRestFrame.rotation.ToQuaternion();
                    newInQuat = parentQuat.TransformToParent(newInQuat);
                    rglSkeletonAnimStruct.SetOutQuat(outAnimStructPtr, i, newInQuat, new IntPtr(skeletonModelPtr));
                }
                else
                {
                    pastLocalQuat = parentQuat.TransformToParent(pastLocalQuat);
                    rglSkeletonAnimStruct.SetOutQuat(outAnimStructPtr, i, pastLocalQuat, new IntPtr(skeletonModelPtr));
                }
            }
        }
        #endregion

        #region Skeleton Set Bone Scale
        private static IntPtr rglSkeleton_SetBoneScaleAddr;
        [UnmanagedFunctionPointer(CallingConvention.ThisCall, SetLastError = true)]
#if Editor
        unsafe public delegate void rglSkeleton_SetBoneScaleDelegate(UIntPtr skeletonPtr, sbyte boneIndex, Vec3* newScale, char* debugParam);
#else
        unsafe public delegate void rglSkeleton_SetBoneScaleDelegate(UIntPtr skeletonPtr, sbyte boneIndex, Vec3* newScale);
#endif
        public static rglSkeleton_SetBoneScaleDelegate call_rglSkeleton_SetBoneScale;
#endregion

        #region DebugMethod
#if DEBUG
        private delegate void Callback_DebugMethodDelegate(IntPtr animPtr, IntPtr skeletonModelPtr, byte boneIndex, IntPtr outQuat);
        unsafe static private void Callback_DebugMethod(IntPtr animPtr, IntPtr skeletonModelPtr, byte boneIndex, IntPtr outQuat)
        {
            
        }
#endif
#endregion

        [UnmanagedFunctionPointer(CallingConvention.ThisCall, SetLastError = true)]
        public delegate void ShowErrorMessageDelegate([MarshalAs(UnmanagedType.LPStr)] string msg);
        public void ShowErrorMessage(string msg)
        {
            msg = $"NativeHook: ({msg})";
            InformationManager.DisplayMessage(new InformationMessage(msg, ErrorColor));
            MBDebug.Print(msg);
        }
    }
}