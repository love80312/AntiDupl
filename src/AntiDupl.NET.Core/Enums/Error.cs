
﻿namespace AntiDupl.NET.Core.Enums
{
    /// <summary>
    /// Represents an error or success status returned by the AntiDupl core.
    /// Numeric values are part of the native API contract.
    /// </summary>
    public enum Error
    {
        /// <summary>The operation completed successfully.</summary>
        Ok = 0,
        /// <summary>An unspecified error occurred.</summary>
        Unknown = 1,
        /// <summary>Access to the requested resource was denied.</summary>
        AccessDenied = 2,
        /// <summary>A pointer passed to the native API is invalid.</summary>
        InvalidPointer = 3,
        /// <summary>The supplied file format is invalid or unsupported.</summary>
        InvalidFileFormat = 4,
        /// <summary>The specified path category is invalid.</summary>
        InvalidPathType = 5,
        /// <summary>The specified option category is invalid.</summary>
        InvalidOptionsType = 6,
        /// <summary>The specified file category is invalid.</summary>
        InvalidFileType = 7,
        /// <summary>The specified result sort type is invalid.</summary>
        InvalidSortType = 8,
        /// <summary>The specified global action type is invalid.</summary>
        InvalidGlobalActionType = 9,
        /// <summary>The specified thread identifier is invalid.</summary>
        InvalidThreadId = 10,
        /// <summary>The supplied starting position is invalid.</summary>
        InvalidStartPosition = 11,
        /// <summary>The output buffer is too small for the requested data.</summary>
        OutputBufferIsTooSmall = 12,
        /// <summary>The requested file does not exist.</summary>
        FileIsNotExists = 13,
        /// <summary>The requested file could not be opened.</summary>
        CantOpenFile = 14,
        /// <summary>The requested file could not be created.</summary>
        CantCreateFile = 15,
        /// <summary>The requested file could not be read.</summary>
        CantReadFile = 16,
        /// <summary>The requested file could not be written.</summary>
        CantWriteFile = 17,
        /// <summary>The supplied file name is invalid.</summary>
        InvalidFileName = 18,
        /// <summary>The specified local action type is invalid.</summary>
        InvalidLocalActionType = 19,
        /// <summary>The specified action target type is invalid.</summary>
        InvalidTargetType = 20,
        /// <summary>The supplied item index is invalid.</summary>
        InvalidIndex = 21,
        /// <summary>The operation has no valid target.</summary>
        ZeroTarget = 22,
        /// <summary>The supplied path exceeds the supported path length.</summary>
        PathTooLong = 23,
        /// <summary>The image file could not be loaded.</summary>
        CantLoadImage = 24,
        /// <summary>The supplied bitmap data is invalid.</summary>
        InvalidBitmap = 25,
        /// <summary>The specified worker thread type is invalid.</summary>
        InvalidThreadType = 26,
        /// <summary>The specified action-enabled condition is invalid.</summary>
        InvalidActionEnableType = 27,
        /// <summary>The supplied combination of parameters is invalid.</summary>
        InvalidParameterCombination = 28,
        /// <summary>The specified current-image rename type is invalid.</summary>
        InvalidRenameCurrentType = 29,
        /// <summary>The specified information type is invalid.</summary>
        InvalidInfoType = 30,
        /// <summary>The specified result group identifier is invalid.</summary>
        InvalidGroupId = 31,
        /// <summary>The specified selection operation type is invalid.</summary>
        InvalidSelectionType = 32,
    }
}
