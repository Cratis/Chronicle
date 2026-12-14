// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Chronicle.Captures.Engine.for_ApiCaptureSourceReader.when_reading;

public class a_response_with_a_byte_budget : given.an_api_capture_source_reader
{
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 17)]
    public async Task should_reject_oversized_responses_without_buffering_the_body(bool hasContentLength, int expectedRead)
    {
        _maximumResponseBytes = 16;
        var stream = new response_stream(new byte[1024]);
        _content = new StreamContent(stream);
        if (hasContentLength)
        {
            _content.Headers.ContentLength = 1024;
        }

        var error = await Catch.Exception(() => _reader.Read(_eventStore, _source));

        error.ShouldBeOfExactType<CaptureResponseTooLarge>();
        stream.BytesRead.ShouldEqual(expectedRead);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task should_parse_a_response_at_or_below_the_limit(int extraBytes)
    {
        var bytes = Encoding.UTF8.GetBytes("[{\"id\":\"å\"}]");
        _maximumResponseBytes = bytes.Length + extraBytes;
        _content = new StreamContent(new response_stream(bytes));

        var items = await _reader.Read(_eventStore, _source);

        items.Single()["id"]!.GetValue<string>().ShouldEqual("å");
    }

    class response_stream(byte[] bytes) : Stream
    {
        public int BytesRead { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var length = Math.Min(count, bytes.Length - BytesRead);
            bytes.AsSpan(BytesRead, length).CopyTo(buffer.AsSpan(offset, length));
            BytesRead += length;
            return length;
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
