#include "pch.h"
#include "AiTickHook.h"
#include "rglAgentAi.h"
using namespace std;

LPCVOID AiTickHook::Address = 0;
const string AiTickHook::Name = "AiTick";
const NativeHookConfiguration AiTickHook::ConfigValue = Config_AiTick;
#if EDITOR
void(*AiTickHook::Original)(LPVOID, float, LPVOID, LPVOID) = 0;
const string AiTickHook::Signature = "48 8b c4 f3 0f 11 48 ? 55 41 54 41 55";
#else
void(*AiTickHook::Original)(LPVOID, float) = 0;
const string AiTickHook::Signature = "48 8b c4 f3 0f 11 48 ? 55 41 54 41 55";
#endif
void(*AiTickHook::ManagedCallback)(int agentObjId, float dt) = 0;
bool(*AiTickHook::PreManagedCallback)(int agentObjId, float dt) = 0;
void(*AiTickHook::ChangedIntentManagedCallback)(int agentObjId, uint32_t changeType, uint32_t oldEventFlags, uint32_t newEventFlags, uint32_t oldMoveFlags, uint32_t newMoveFlags, int oldState, int newState, int oldTargetIndex, int newTargetIndex, float dt) = 0;
std::atomic<uint32_t> AiTickHook::ChangedIntentFilterMask{ 0u };

constexpr uint32_t RGL_MOVE_MASK = 0x3Fu;
constexpr uint32_t RGL_ATTACK_MASK = 0x3C0u;
constexpr uint32_t RGL_DEFEND_MASK = 0xFC00u;

static inline uint32_t ComputeIntentChangeType(uint32_t beforeEvent, uint32_t afterEvent, uint32_t beforeMove, uint32_t afterMove, int beforeState, int afterState, int beforeTarget, int afterTarget)
{
	uint32_t changeType = 0;
	if (afterEvent != beforeEvent) changeType |= 1u;
	uint32_t moveDiff = afterMove ^ beforeMove;
	if (moveDiff & RGL_MOVE_MASK) changeType |= 2u;
	if (moveDiff & RGL_ATTACK_MASK) changeType |= 4u;
	if (moveDiff & RGL_DEFEND_MASK) changeType |= 8u;
	if (moveDiff & ~(RGL_MOVE_MASK | RGL_ATTACK_MASK | RGL_DEFEND_MASK)) changeType |= 16u;
	if (afterState != beforeState) changeType |= 32u;
	if (afterTarget != beforeTarget) changeType |= 64u;
	if ((beforeMove & RGL_ATTACK_MASK) == 0 && (afterMove & RGL_ATTACK_MASK) != 0) changeType |= 128u;
	if ((beforeMove & RGL_DEFEND_MASK) == 0 && (afterMove & RGL_DEFEND_MASK) != 0) changeType |= 256u;
	return changeType;
}

static inline void ReadAiSnapshot(LPBYTE agentPtr, uint32_t& outEvent, uint32_t& outMove, int& outState, int& outTarget)
{
	outEvent = *(uint32_t*)(agentPtr + RGL_AGENT_event_control_flags);
	outMove = *(uint32_t*)(agentPtr + RGL_AGENT_movement_control_flags);
	LPBYTE aiPtr = *(LPBYTE*)(agentPtr + RGL_AGENT_agent_ai);
	if (aiPtr != nullptr)
	{
		outState = *(int*)(aiPtr + RGL_AGENT_AI_state);
		outTarget = *(int*)(aiPtr + RGL_AGENT_AI_target_agent_index);
	}
	else
	{
		outState = -1;
		outTarget = -1;
	}
}

#if EDITOR
void AiTickHook::Detour(LPBYTE agentPtr, float dt, LPVOID debugParam1Ptr, LPVOID debugParam2Ptr)
{
	int agentObjId = *(int*)(agentPtr + RGL_AGENT_obj_id);
	uint32_t filterMask = ChangedIntentFilterMask.load(std::memory_order_relaxed);
	bool trackIntent = (ChangedIntentManagedCallback != 0) && (filterMask != 0);
	uint32_t beforeEvent = 0, beforeMove = 0;
	int beforeState = -1, beforeTarget = -1;
	if (trackIntent)
	{
		ReadAiSnapshot(agentPtr, beforeEvent, beforeMove, beforeState, beforeTarget);
	}
	bool runOriginal = true;
	if (PreManagedCallback != 0)
	{
		runOriginal = PreManagedCallback(agentObjId, dt);
	}
	if (runOriginal)
	{
		Original(agentPtr, dt, debugParam1Ptr, debugParam2Ptr);
	}
	if (trackIntent)
	{
		uint32_t afterEvent = 0, afterMove = 0;
		int afterState = -1, afterTarget = -1;
		ReadAiSnapshot(agentPtr, afterEvent, afterMove, afterState, afterTarget);
		uint32_t changeType = ComputeIntentChangeType(beforeEvent, afterEvent, beforeMove, afterMove, beforeState, afterState, beforeTarget, afterTarget);
		if ((changeType & filterMask) != 0)
		{
			ChangedIntentManagedCallback(agentObjId, changeType, beforeEvent, afterEvent, beforeMove, afterMove, beforeState, afterState, beforeTarget, afterTarget, dt);
		}
	}
	if (ManagedCallback != 0)
	{
		ManagedCallback(agentObjId, dt);
	}
}
#else
void AiTickHook::Detour(LPBYTE agentPtr, float dt)
{
	int agentObjId = *(int*)(agentPtr + RGL_AGENT_obj_id);
	uint32_t filterMask = ChangedIntentFilterMask.load(std::memory_order_relaxed);
	bool trackIntent = (ChangedIntentManagedCallback != 0) && (filterMask != 0);
	uint32_t beforeEvent = 0, beforeMove = 0;
	int beforeState = -1, beforeTarget = -1;
	if (trackIntent)
	{
		ReadAiSnapshot(agentPtr, beforeEvent, beforeMove, beforeState, beforeTarget);
	}
	bool runOriginal = true;
	if (PreManagedCallback != 0)
	{
		runOriginal = PreManagedCallback(agentObjId, dt);
	}
	if (runOriginal)
	{
		Original(agentPtr, dt);
	}
	if (trackIntent)
	{
		uint32_t afterEvent = 0, afterMove = 0;
		int afterState = -1, afterTarget = -1;
		ReadAiSnapshot(agentPtr, afterEvent, afterMove, afterState, afterTarget);
		uint32_t changeType = ComputeIntentChangeType(beforeEvent, afterEvent, beforeMove, afterMove, beforeState, afterState, beforeTarget, afterTarget);
		if ((changeType & filterMask) != 0)
		{
			ChangedIntentManagedCallback(agentObjId, changeType, beforeEvent, afterEvent, beforeMove, afterMove, beforeState, afterState, beforeTarget, afterTarget, dt);
		}
	}
	if (ManagedCallback != 0)
	{
		ManagedCallback(agentObjId, dt);
	}
}
#endif

void AiTickHook::SetChangedIntentFilterMask(uint32_t mask)
{
	ChangedIntentFilterMask.store(mask, std::memory_order_relaxed);
}

void AiTickHook::Create(NativeHookConfiguration currentConfig, LPCVOID nativeDLLAdress, std::vector<BYTE>* buffer, LPCVOID managedCallback, LPCVOID preManagedCallback, LPCVOID changedIntentManagedCallback)
{
	if ((currentConfig & ConfigValue) == 0) return;
	ManagedCallback = (void(*)(int, float))managedCallback;
	PreManagedCallback = (bool(*)(int, float))preManagedCallback;
	ChangedIntentManagedCallback = (void(*)(int, uint32_t, uint32_t, uint32_t, uint32_t, uint32_t, int, int, int, int, float))changedIntentManagedCallback;
	Helpers::CreateHook(currentConfig, nativeDLLAdress, buffer, &Address, Signature, Name, Detour, (LPVOID*)&Original);
}

