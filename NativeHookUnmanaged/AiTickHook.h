#pragma once
#include <atomic>
#include <string>
#include "framework.h"
#include "Structs.h"
class AiTickHook
{
private:
	static LPCVOID Address;
	const static NativeHookConfiguration ConfigValue;
	const static std::string Name;
	const static std::string Signature;
	static void(*ManagedCallback)(int agentObjId, float dt);
	static bool(*PreManagedCallback)(int agentObjId, float dt);
	static void(*ChangedIntentManagedCallback)(int agentObjId, uint32_t changeType, uint32_t oldEventFlags, uint32_t newEventFlags, uint32_t oldMoveFlags, uint32_t newMoveFlags, int oldState, int newState, int oldTargetIndex, int newTargetIndex, float dt);
	static std::atomic<uint32_t> ChangedIntentFilterMask;
#if EDITOR
	static void(*Original)(LPVOID, float, LPVOID, LPVOID);
	void static Detour(LPBYTE agentPtr, float dt, LPVOID debugParam1Ptr, LPVOID debugParam2Ptr);
#else 
	static void(*Original)(LPVOID, float);
	void static Detour(LPBYTE agentPtr, float dt);
#endif
public:
	static void Create(NativeHookConfiguration currentConfig, LPCVOID nativeDLLAdress, std::vector<BYTE>* buffer, LPCVOID managedCallback, LPCVOID preManagedCallback, LPCVOID changedIntentManagedCallback);
	static void SetChangedIntentFilterMask(uint32_t mask);
};

