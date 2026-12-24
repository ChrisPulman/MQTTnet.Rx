// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace MQTTnet.Rx.Toolkit.Devices;

/// <summary>Defines the data types of Sparkplug B metrics.</summary>
internal enum SparkplugDataType
{
    /// <summary>The type is not known.</summary>
    Unknown = 0,

    /// <summary>A signed number of 8 bits.</summary>
    Int8 = 1,

    /// <summary>A signed number of 16 bits.</summary>
    Int16 = 2,

    /// <summary>A signed number of 32 bits.</summary>
    Int32 = 3,

    /// <summary>A signed number of 64 bits.</summary>
    Int64 = 4,

    /// <summary>A number of 8 bits without a sign.</summary>
    UInt8 = 5,

    /// <summary>A number of 16 bits without a sign.</summary>
    UInt16 = 6,

    /// <summary>A number of 32 bits without a sign.</summary>
    UInt32 = 7,

    /// <summary>A number of 64 bits without a sign.</summary>
    UInt64 = 8,

    /// <summary>A floating point number of 32 bits.</summary>
    Float = 9,

    /// <summary>A floating point number of 64 bits.</summary>
    Double = 10,

    /// <summary>A truth value.</summary>
    Boolean = 11,

    /// <summary>A text.</summary>
    String = 12,

    /// <summary>A time in milliseconds since 1970.</summary>
    DateTime = 13,

    /// <summary>A long text.</summary>
    Text = 14,

    /// <summary>A unique identifier as text.</summary>
    Uuid = 15,

    /// <summary>A table.</summary>
    DataSet = 16,

    /// <summary>A byte array.</summary>
    Bytes = 17,

    /// <summary>The content of a file.</summary>
    File = 18,

    /// <summary>A structure.</summary>
    Template = 19,
}
