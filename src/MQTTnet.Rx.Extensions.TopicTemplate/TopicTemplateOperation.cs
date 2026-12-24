// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MQTTnet.Extensions.TopicTemplate;
using MQTTnet.Packets;
using MQTTnet.Protocol;
#if REACTIVE_SHIM
using MQTTnet.Rx.Extensions.Reactive;
#endif

#if REACTIVE_SHIM
namespace MQTTnet.Rx.Extensions.TopicTemplate.Reactive;
#else
namespace MQTTnet.Rx.Extensions.TopicTemplate;
#endif

/// <summary>Runs topic-template operations.</summary>
internal static class TopicTemplateOperation
{
    /// <summary>Wraps a task result as a cold asynchronous observable operation.</summary>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="operation">The task factory.</param>
    /// <returns>A cold asynchronous observable operation.</returns>
    /// <remarks>Subscribing starts the operation without waiting for it, and disposing the subscription cancels it.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservableAsync<T> Observe<T>(Func<CancellationToken, Task<T>> operation) =>
        SignalAsync.FromAsync(cancellationToken => new ValueTask<T>(operation(cancellationToken)));

    /// <summary>Gets the topic filter of a template.</summary>
    /// <param name="topicTemplate">The topic template.</param>
    /// <param name="subtree">Whether to include the topic subtree.</param>
    /// <returns>The topic filter.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string GetTopicFilter(MqttTopicTemplate topicTemplate, bool subtree) =>
        subtree ? topicTemplate.TopicTreeRootFilter : topicTemplate.TopicFilter;

    /// <summary>Gets a template that reads the parameters of matching topics.</summary>
    /// <param name="topicTemplate">The topic template.</param>
    /// <param name="subtree">Whether to include the topic subtree.</param>
    /// <returns>The template, extended by the subtree wildcard when the subtree is included.</returns>
    internal static MqttTopicTemplate GetParser(MqttTopicTemplate topicTemplate, bool subtree)
    {
        var template = topicTemplate.Template;
        if (!subtree || template.EndsWith('#'))
        {
            return topicTemplate;
        }

        return new(template.EndsWith('/') ? $"{template}#" : $"{template}/#");
    }

    /// <summary>Reads the parameters of a topic that matches a template.</summary>
    /// <param name="parser">The topic template.</param>
    /// <param name="topic">The matching topic.</param>
    /// <returns>The parameter values by name.</returns>
    internal static Dictionary<string, string> ReadParameters(MqttTopicTemplate parser, string topic)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (parameter, _, value) in parser.ParseParameterValues(topic))
        {
            values[parameter] = value;
        }

        return values;
    }

    /// <summary>Subscribes to a template and receives its messages with their parameters.</summary>
    /// <param name="client">The connected client.</param>
    /// <param name="topicTemplate">The topic template.</param>
    /// <param name="qualityOfServiceLevel">The quality-of-service level.</param>
    /// <param name="subtree">Whether to include the topic subtree.</param>
    /// <param name="receive">Receives the messages.</param>
    /// <param name="cancellationToken">Cancels subscribing.</param>
    /// <returns>The active subscription.</returns>
    internal static Task<MqttMessageSubscription> SubscribeAsync(
        IMqttClient client,
        MqttTopicTemplate topicTemplate,
        MqttQualityOfServiceLevel qualityOfServiceLevel,
        bool subtree,
        Func<MqttTopicTemplateMessage, ValueTask> receive,
        CancellationToken cancellationToken)
    {
        var parser = GetParser(topicTemplate, subtree);
        var filter = new MqttTopicFilter { Topic = GetTopicFilter(topicTemplate, subtree), QualityOfServiceLevel = qualityOfServiceLevel };
        return MqttMessageSubscription.StartAsync(
            client,
            filter,
            message => receive(new(message, ReadParameters(parser, message.Topic))),
            cancellationToken);
    }
}
