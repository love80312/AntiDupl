namespace AntiDupl.NET.Core.Enums
{
    /// <summary>
    /// Specifies the error values used by the native API.
    /// </summary>
    [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:IdentifiersShouldNotMatchKeywords", Justification = "Error is the established public API name; renaming the enum would break existing consumers.")]
    public enum Error
    {
        /// <summary>
        /// Indicates the ok status code.
        /// </summary>
        Ok = 0,
        /// <summary>
        /// Indicates the unknown status code.
        /// </summary>
        Unknown = 1,
        /// <summary>
        /// Indicates the access denied status code.
        /// </summary>
        AccessDenied = 2,
        /// <summary>
        /// Indicates the invalid pointer status code.
        /// </summary>
        InvalidPointer = 3,
        /// <summary>
        /// Indicates the invalid file format status code.
        /// </summary>
        InvalidFileFormat = 4,
        /// <summary>
        /// Indicates the invalid path type status code.
        /// </summary>
        InvalidPathType = 5,
        /// <summary>
        /// Indicates the invalid options type status code.
        /// </summary>
        InvalidOptionsType = 6,
        /// <summary>
        /// Indicates the invalid file type status code.
        /// </summary>
        InvalidFileType = 7,
        /// <summary>
        /// Indicates the invalid sort type status code.
        /// </summary>
        InvalidSortType = 8,
        /// <summary>
        /// Indicates the invalid global action type status code.
        /// </summary>
        InvalidGlobalActionType = 9,
        /// <summary>
        /// Indicates the invalid thread id status code.
        /// </summary>
        InvalidThreadId = 10,
        /// <summary>
        /// Indicates the invalid start position status code.
        /// </summary>
        InvalidStartPosition = 11,
        /// <summary>
        /// Indicates the output buffer is too small status code.
        /// </summary>
        OutputBufferIsTooSmall = 12,
        /// <summary>
        /// Indicates the file is not exists status code.
        /// </summary>
        FileIsNotExists = 13,
        /// <summary>
        /// Indicates the cant open file status code.
        /// </summary>
        CantOpenFile = 14,
        /// <summary>
        /// Indicates the cant create file status code.
        /// </summary>
        CantCreateFile = 15,
        /// <summary>
        /// Indicates the cant read file status code.
        /// </summary>
        CantReadFile = 16,
        /// <summary>
        /// Indicates the cant write file status code.
        /// </summary>
        CantWriteFile = 17,
        /// <summary>
        /// Indicates the invalid file name status code.
        /// </summary>
        InvalidFileName = 18,
        /// <summary>
        /// Indicates the invalid local action type status code.
        /// </summary>
        InvalidLocalActionType = 19,
        /// <summary>
        /// Indicates the invalid target type status code.
        /// </summary>
        InvalidTargetType = 20,
        /// <summary>
        /// Indicates the invalid index status code.
        /// </summary>
        InvalidIndex = 21,
        /// <summary>
        /// Indicates the zero target status code.
        /// </summary>
        ZeroTarget = 22,
        /// <summary>
        /// Indicates the path too long status code.
        /// </summary>
        PathTooLong = 23,
        /// <summary>
        /// Indicates the cant load image status code.
        /// </summary>
        CantLoadImage = 24,
        /// <summary>
        /// Indicates the invalid bitmap status code.
        /// </summary>
        InvalidBitmap = 25,
        /// <summary>
        /// Indicates the invalid thread type status code.
        /// </summary>
        InvalidThreadType = 26,
        /// <summary>
        /// Indicates the invalid action enable type status code.
        /// </summary>
        InvalidActionEnableType = 27,
        /// <summary>
        /// Indicates the invalid parameter combination status code.
        /// </summary>
        InvalidParameterCombination = 28,
        /// <summary>
        /// Indicates the invalid rename current type status code.
        /// </summary>
        InvalidRenameCurrentType = 29,
        /// <summary>
        /// Indicates the invalid info type status code.
        /// </summary>
        InvalidInfoType = 30,
        /// <summary>
        /// Indicates the invalid group id status code.
        /// </summary>
        InvalidGroupId = 31,
        /// <summary>
        /// Indicates the invalid selection type status code.
        /// </summary>
        InvalidSelectionType = 32,
    }
}
