using System;
using System.Collections.Generic;
using CompanionSuite.Diagnostics;
using Xunit;

namespace CompanionSuite.Tests
{
    public class QuietBufferTests
    {
        private readonly List<string> _out = new List<string>();
        private readonly QuietBuffer _buffer;

        public QuietBufferTests()
        {
            _buffer = new QuietBuffer(_out.Add);
        }

        [Fact]
        public void Unchanged_IsDropped()
        {
            _buffer.Begin(false);
            _buffer.Write("a");
            _buffer.End(false);
            Assert.Empty(_out);
        }

        [Fact]
        public void End_ReportsWhatHappened()
        {
            _buffer.Begin(false);
            _buffer.Begin(false);
            Assert.Equal(QuietEnd.Nested, _buffer.End(false));
            Assert.Equal(QuietEnd.Dropped, _buffer.End(false));

            _buffer.Begin(false);
            _buffer.Write("a");
            Assert.Equal(QuietEnd.Emitted, _buffer.End(true));

            _buffer.Begin(true); // pass-through: lines were never held back, so nothing was dropped
            Assert.Equal(QuietEnd.Emitted, _buffer.End(false));
        }

        [Fact]
        public void Changed_IsFlushedInOrder()
        {
            _buffer.Begin(false);
            _buffer.Write("a");
            _buffer.Write("b");
            _buffer.End(true);
            Assert.Equal(new[] { "a", "b" }, _out);
        }

        [Fact]
        public void Keep_FlushesEvenWhenUnchanged()
        {
            _buffer.Begin(false);
            _buffer.Write("suggestion");
            _buffer.Keep();
            _buffer.End(false);
            Assert.Equal(new[] { "suggestion" }, _out);
        }

        [Fact]
        public void Flush_OnError_EmitsEarlierLinesAndPassesLaterOnesThrough()
        {
            _buffer.Begin(false);
            _buffer.Write("before");
            _buffer.Flush();
            Assert.Equal(new[] { "before" }, _out);
            _buffer.Write("error");
            Assert.Equal(new[] { "before", "error" }, _out);
            _buffer.End(false);
            Assert.Equal(2, _out.Count);
        }

        [Fact]
        public void PassThrough_WritesImmediately()
        {
            _buffer.Begin(true);
            _buffer.Write("a");
            Assert.Equal(new[] { "a" }, _out);
            _buffer.End(false);
        }

        [Fact]
        public void Nested_InnerJoinsOuter_AndInnerChangePropagates()
        {
            _buffer.Begin(false);
            _buffer.Write("outer");
            _buffer.Begin(false);
            _buffer.Write("inner");
            _buffer.End(true);
            Assert.Empty(_out);
            Assert.Equal(1, _buffer.Depth);
            _buffer.End(false);
            Assert.Equal(new[] { "outer", "inner" }, _out);
            Assert.Equal(0, _buffer.Depth);
        }

        [Fact]
        public void Nested_NothingChanged_DropsAll()
        {
            _buffer.Begin(false);
            _buffer.Begin(false);
            _buffer.Write("x");
            _buffer.End(false);
            _buffer.End(false);
            Assert.Empty(_out);
        }

        [Fact]
        public void UnbalancedEnd_IsIgnored_AndNextSectionStillWorks()
        {
            Assert.Equal(QuietEnd.NotOpen, _buffer.End(true));
            Assert.Equal(0, _buffer.Depth);
            _buffer.Begin(false);
            _buffer.Write("a");
            _buffer.End(false);
            Assert.Empty(_out);
        }

        [Fact]
        public void KeepFlag_DoesNotLeakIntoNextSection()
        {
            _buffer.Begin(false);
            _buffer.Keep();
            _buffer.End(false);
            _buffer.Begin(false);
            _buffer.Write("quiet");
            _buffer.End(false);
            Assert.Empty(_out);
        }

        [Fact]
        public void Reset_WhileOpen_FlushesHeldLines()
        {
            _buffer.Begin(false);
            _buffer.Write("held");
            _buffer.Reset();
            Assert.Equal(new[] { "held" }, _out);
            Assert.Equal(0, _buffer.Depth);
            Assert.False(_buffer.IsBuffering);
        }

        [Fact]
        public void EndChanged_AfterFlush_DoesNotEmitTwice()
        {
            _buffer.Begin(false);
            _buffer.Write("a");
            _buffer.Flush();
            _buffer.End(true);
            Assert.Equal(new[] { "a" }, _out);
        }

        [Fact]
        public void Keep_AtDepthZero_DoesNotLeakIntoNextBegin()
        {
            _buffer.Keep();
            _buffer.Begin(false);
            _buffer.Write("a");
            _buffer.End(false);
            Assert.Empty(_out);
        }

        [Fact]
        public void Scope_EndThrowing_IsSwallowed()
        {
            var scope = new PassScope((changed, summary) => throw new InvalidOperationException());
            scope.Dispose();
        }

        [Fact]
        public void Scope_Dispose_EndsSection_OnceOnly()
        {
            var ends = new List<string>();
            var scope = new PassScope((changed, summary) => ends.Add(changed + ":" + summary));
            scope.Complete(false, "done");
            scope.Dispose();
            scope.Dispose();
            Assert.Equal(new[] { "False:done" }, ends);
        }

        [Fact]
        public void Scope_DisposeOnException_CountsAsChanged()
        {
            var ends = new List<string>();
            try
            {
                using (new PassScope((changed, summary) => ends.Add(changed + ":" + summary)))
                {
                    throw new InvalidOperationException("boom");
                }
            }
            catch (InvalidOperationException)
            {
            }

            Assert.Equal(new[] { "True:aborted after error" }, ends);
        }

        [Fact]
        public void Scope_Fail_KeepsSection()
        {
            var ends = new List<string>();
            using (var scope = new PassScope((changed, summary) => ends.Add(changed + ":" + summary)))
            {
                scope.Fail("failed");
            }

            Assert.Equal(new[] { "True:failed" }, ends);
        }
    }
}
