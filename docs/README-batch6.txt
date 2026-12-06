AntiDupl memory-safety batch 6

Target branch snapshot: love80312/AntiDupl, a_float
Replacement path:
  src/AntiDupl/adImageInfoStorage.cpp

Changes:
- Cap image-info database records at 1,000,000 before vector reserve/allocation.
- Translate allocation failures during reserve / record creation into the existing invalid-file-format error path.
- Use temporary unique ownership while adding records to the owning list and lookup vector, preventing a partially inserted record from leaking.
- Roll back the owning-list insertion if lookup-vector insertion fails.

Compatibility note: previously accepted databases containing more than one million image-info records will now be rejected. No existing user database was available to validate this limit.

Not compiled or runtime-tested on Windows.
