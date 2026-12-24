// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Sets client options that MQTTnet's options builder does not cover.</summary>
public static class MqttClientOptionsExtensions
{
    /// <summary>Sets options on built client options.</summary>
    /// <param name="options">The options to change.</param>
    extension(MqttClientOptions options)
    {
        /// <summary>Sets whether the client rejects features that the broker does not support.</summary>
        /// <param name="isEnabled"><see langword="true"/> to throw for unsupported features before anything is sent.</param>
        /// <returns>The same options for chaining.</returns>
        public MqttClientOptions WithFeatureValidation(bool isEnabled)
        {
            ArgumentNullException.ThrowIfNull(options);
            options.ValidateFeatures = isEnabled;
            return options;
        }

        /// <summary>Sets the size of the buffer that packets are written to.</summary>
        /// <param name="initialSize">The initial size in bytes.</param>
        /// <param name="maximumSize">The size in bytes that the buffer keeps after a larger packet.</param>
        /// <returns>The same options for chaining.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="initialSize"/> is less than one, or
        /// <paramref name="maximumSize"/> is less than <paramref name="initialSize"/>.</exception>
        public MqttClientOptions WithWriterBuffer(int initialSize, int maximumSize)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentOutOfRangeException.ThrowIfLessThan(initialSize, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(maximumSize, initialSize);
            options.WriterBufferSize = initialSize;
            options.WriterBufferSizeMax = maximumSize;
            return options;
        }
    }
}
