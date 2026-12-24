// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Client.Reactive;
#else
namespace MQTTnet.Rx.Client;
#endif

/// <summary>Provides access to the refused filters of subscribe and unsubscribe results.</summary>
public static class MqttSubscriptionResultExtensions
{
    /// <summary>Provides the outcome of a subscribe request.</summary>
    /// <param name="result">The result returned by the broker.</param>
    extension(MqttClientSubscribeResult result)
    {
        /// <summary>Gets a value indicating whether the broker accepted every filter.</summary>
        public bool IsSuccess => result.FailedItems.Count == 0;

        /// <summary>Gets the filters that the broker refused, with their reason codes.</summary>
        public IReadOnlyList<MqttClientSubscribeResultItem> FailedItems
        {
            get
            {
                ArgumentNullException.ThrowIfNull(result);
                List<MqttClientSubscribeResultItem> failed = [];
                foreach (var item in result.Items)
                {
                    if (item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2)
                    {
                        failed.Add(item);
                    }
                }

                return failed;
            }
        }
    }

    /// <summary>Provides the outcome of an unsubscribe request.</summary>
    /// <param name="result">The result returned by the broker.</param>
    extension(MqttClientUnsubscribeResult result)
    {
        /// <summary>Gets a value indicating whether none of the filters is subscribed any more.</summary>
        public bool IsSuccess => result.FailedItems.Count == 0;

        /// <summary>Gets the filters that the broker did not remove, with their reason codes.</summary>
        public IReadOnlyList<MqttClientUnsubscribeResultItem> FailedItems
        {
            get
            {
                ArgumentNullException.ThrowIfNull(result);
                List<MqttClientUnsubscribeResultItem> failed = [];
                foreach (var item in result.Items)
                {
                    if (item.ResultCode > MqttClientUnsubscribeResultCode.NoSubscriptionExisted)
                    {
                        failed.Add(item);
                    }
                }

                return failed;
            }
        }
    }
}
