#pragma once
#include <string>
#include "framework.h"
#include "Structs.h"
#include "rglAgentRecord.h"

class AgentPhysicsStepHook
{
private:
	static LPCVOID Address;
	const static NativeHookConfiguration ConfigValue;
	const static std::string Name;
	const static std::string Signature;
	static bool(*PreManagedCallback)(int agentIndex, float dt, LPVOID dynamicsSystemPtr, LPVOID agentRecordPtr);
	static void(*PostManagedCallback)(int agentIndex, float dt, LPVOID dynamicsSystemPtr, LPVOID agentRecordPtr);
	static void(*Original)(LPBYTE, LPVOID, float, LPBYTE);
	static void Detour(LPBYTE dynamicsSystemPtr, LPVOID missionPtr, float dt, LPBYTE agentRecPtr);
public:
	static void Create(NativeHookConfiguration currentConfig, LPCVOID nativeDLLAdress, std::vector<BYTE>* buffer, LPCVOID preManagedCallback, LPCVOID postManagedCallback);
};
