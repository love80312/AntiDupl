AntiDupl memory-safety batch 5

Target branch snapshot: love80312/AntiDupl, a_float
Replacement path:
  src/AntiDupl/adFileStream.cpp

Changes:
- Bound serialized strings to 16 MiB before resizing; reject invalid sizes and size_t multiplication overflow.
- Validate 64-bit serialized lengths before conversion to size_t.
- ReadFile / WriteFile in bounded DWORD chunks rather than truncating size_t to DWORD.
- Detect zero-progress / short read-write conditions.
- Close and invalidate file handles on every constructor exception path.

This batch has not been compiled or runtime-tested on Windows. Keep the repository's existing file encoding (UTF-8/ASCII source; BOM is not required) when replacing.
