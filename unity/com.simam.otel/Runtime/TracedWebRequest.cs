using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Networking;

namespace Simam.Otel
{
    /// <summary>
    /// A UnityWebRequest sent inside a client span, so the server's spans join the same trace. Yield it in a coroutine
    /// or await it.
    /// </summary>
    /// <remarks>
    /// Not a UnityWebRequestAsyncOperation, on purpose: Unity resumes a coroutine waiting on one before it raises
    /// <c>completed</c>, so a <c>using</c> block would dispose the request before the span could read its status.
    /// </remarks>
    public sealed class TracedWebRequest : CustomYieldInstruction, INotifyCompletion
    {
        private readonly UnityWebRequest request;
        private readonly Span span;
        private Action continuation;

        private TracedWebRequest(UnityWebRequest request, Span span)
        {
            this.request = request;
            this.span = span;
        }

        public override bool keepWaiting => !IsCompleted;

        /// <summary>True once the request has finished and its span has ended.</summary>
        public bool IsCompleted { get; private set; }

        /// <summary>
        /// Use in place of <c>request.SendWebRequest()</c>. Adds the <c>traceparent</c> header, so only use it for
        /// servers that should see your trace ids.
        /// </summary>
        /// <param name="request">The request, not yet sent. You still own it and dispose it.</param>
        /// <param name="parent">The span this request belongs to, or null to start a new trace.</param>
        /// <param name="urlTemplate">The path with placeholders, such as <c>/levels/{id}</c>, to name the span.</param>
        public static TracedWebRequest Send(UnityWebRequest request, Span parent = null, string urlTemplate = null)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            var tracer = SimamOtel.Tracer;
            var span = tracer == null
                ? Span.None
                : HttpClientSpan.Start(tracer, request.method, request.url, urlTemplate, SimamOtel.ContextOf(parent));
            var traced = new TracedWebRequest(request, span);
            try
            {
                if (tracer != null) request.SetRequestHeader(TraceParent.HeaderName, span.Context.ToString());
                request.SendWebRequest().completed += _ => traced.Finish();
            }
            catch
            {
                HttpClientSpan.End(span, 0, HttpOutcome.ConnectionError);
                throw;
            }

            return traced;
        }

        /// <summary>For the compiler: makes <c>await</c> work.</summary>
        public TracedWebRequest GetAwaiter() => this;

        /// <summary>For the compiler. Read the result from your request.</summary>
        public void GetResult()
        {
        }

        void INotifyCompletion.OnCompleted(Action next)
        {
            if (IsCompleted) next();
            else continuation += next;
        }

        private void Finish()
        {
            try
            {
                HttpClientSpan.End(span, (int)request.responseCode, OutcomeOf(request));
            }
            catch (NullReferenceException)
            {
                // The caller disposed the request before it finished, which cancels it. Unity offers no way to ask.
                HttpClientSpan.End(span, 0, HttpOutcome.Cancelled);
            }

            IsCompleted = true;
            continuation?.Invoke();
        }

        private static HttpOutcome OutcomeOf(UnityWebRequest request)
        {
            switch (request.result)
            {
                case UnityWebRequest.Result.ConnectionError:
                    // Unity has no code for these two, only its message.
                    if (request.error == "Request aborted") return HttpOutcome.Cancelled;
                    if (request.error == "Request timeout") return HttpOutcome.Timeout;
                    return HttpOutcome.ConnectionError;
                case UnityWebRequest.Result.DataProcessingError:
                    return HttpOutcome.DataProcessingError;
                default:
                    return HttpOutcome.Completed;
            }
        }
    }
}
