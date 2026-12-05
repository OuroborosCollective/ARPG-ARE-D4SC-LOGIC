---
run_id: ASHEN-103
task_id: BA-001
producer: ba
status: reviewed
revision: 1
---

# Validation rules

VR-HM-001. Reject an entry transition when its destination identity is absent or not loadable.

VR-HM-002. Reject a return transition when it cannot resolve the originating resource-land anchor.

VR-HM-003. Reject save data whose Mansion route identity conflicts with the expected schema or stable world identity.

VR-HM-004. Reject duplicate dynamic actor identities during load or route re-entry.

VR-HM-005. Fail visual acceptance on missing required material, missing texture reference, error shader, invalid mesh bounds, or absent required collider.

VR-HM-006. Fail navigation acceptance when the entry, required encounter space, or return anchor is unreachable.

VR-HM-007. Fail determinism acceptance when fixed inputs produce different authority outputs, simulation hashes, or stable identities.

VR-HM-008. Fail cleanup when any serialized, Addressables, Resources, scene, editor, or code-driven dynamic reference remains unresolved.
