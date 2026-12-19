using System.Buffers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NodaTime;
using PrayerTimeEngine.Core.Data.WebSocket.Interfaces;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.MyMosq.Interfaces;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.MyMosq.Models.DTOs;

namespace PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.MyMosq.Services;

public partial class MyMosqApiService(
        IWebSocketClientFactory webSocketClientFactory
    ) : IMyMosqApiService
{
    [GeneratedRegex(@"[^\s""]+\.firebasedatabase\.app")]
    private static partial Regex getWebSocketBaseURLExtractionRegex();

    private const string WEBSOCKET_DEFAULT_BASE_URL = "s-euw1b-nss-209.europe-west1.firebasedatabase.app";

    private const string WEBSOCKET_URL_TEMPLATE = "wss://{0}/.ws?v=5&p=1:734647730920:web:7632560710973b246b3f5d&ns=takvim-ch-default-rtdb";

    private const string EXTERNAL_ID_PLACEHOLDER_KEY = "EXTERNAL_ID_PLACEHOLDER";
    private static readonly string s_initiaL_MESSAGE_TEMPLATE = $$"""
        {
            "t": "d",
            "d": {
                "r": 2,
                "a": "g",
                "b": {
                    "p": "/prayerTimes/{{EXTERNAL_ID_PLACEHOLDER_KEY}}"
                }
            }
        }
        """;

    private static ReadOnlySpan<byte> PayloadEndForValidInput => "}}}}}"u8;
    private static ReadOnlySpan<byte> PayloadEndForInvalidInput => "\"d\":null}}}"u8;

    /// <summary>Size of the receive buffer; a message longer than this arrives in several parts.</summary>
    private const int RECEIVE_BUFFER_SIZE = 16 * 1024;

    private const int CONNECT_MAX_ATTEMPTS = 3;
    private static readonly TimeSpan s_connectRetryBaseDelay = TimeSpan.FromMilliseconds(250);

    public async Task<List<MyMosqPrayerTimesDTO>> GetPrayerTimesAsync(LocalDate date, string externalID, CancellationToken cancellationToken)
    {
        List<byte[]> responseMessages = await ReadResponseMessagesAsync(externalID, cancellationToken).ConfigureAwait(false);

        if (!AreResponseMessagesValid(responseMessages))
        {
            throw new InvalidOperationException($"The externalID '{externalID}' led to an invalid response without prayer time data.");
        }

        // The first two messages don't contain our prayer time infos; the rest are the parts of one JSON
        // document. They are read as one sequence of UTF-8 bytes, without joining them into a string:
        // a character split between two parts stays whole, and the year of times (~100 KB) is not copied.
        using var payload = JsonDocument.Parse(ToSequence(responseMessages.Skip(2)));

        // "d": { "b": { "d": { "20240101": { "Asr": ..., "Date": "01.01.2024", ... }, ... } } }
        if (!payload.RootElement.TryGetProperty("d", out JsonElement data)
            || !data.TryGetProperty("b", out JsonElement body)
            || !body.TryGetProperty("d", out JsonElement days)
            || days.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"The externalID '{externalID}' led to a response without deserializable prayer time data.");
        }

        List<MyMosqPrayerTimesDTO> prayerTimes = [];
        foreach (JsonProperty day in days.EnumerateObject())
        {
            prayerTimes.Add(day.Value.Deserialize<MyMosqPrayerTimesDTO>()
                ?? throw new InvalidOperationException($"The externalID '{externalID}' led to a day without deserializable prayer time data."));
        }

        FixPrayerTimes(prayerTimes);
        return prayerTimes;
    }

    /// <summary>The parts as one sequence for the JSON reader, without copying them together.</summary>
    private static ReadOnlySequence<byte> ToSequence(IEnumerable<byte[]> parts)
    {
        BufferSegment? first = null;
        BufferSegment? last = null;

        foreach (byte[] part in parts)
        {
            if (part.Length == 0)
            {
                continue;
            }

            last = last is null ? first = new BufferSegment(part, runningIndex: 0) : last.Append(part);
        }

        return first is null
            ? ReadOnlySequence<byte>.Empty
            : new ReadOnlySequence<byte>(first, 0, last!, last!.Memory.Length);
    }

    private sealed class BufferSegment : ReadOnlySequenceSegment<byte>
    {
        public BufferSegment(ReadOnlyMemory<byte> memory, long runningIndex)
        {
            Memory = memory;
            RunningIndex = runningIndex;
        }

        public BufferSegment Append(ReadOnlyMemory<byte> memory)
        {
            var next = new BufferSegment(memory, RunningIndex + Memory.Length);
            Next = next;
            return next;
        }
    }

    public async Task<bool> ValidateData(
        string externalID,
        CancellationToken cancellationToken)
    {
        List<byte[]> responseMessages = await ReadResponseMessagesAsync(externalID, cancellationToken).ConfigureAwait(false);
        return AreResponseMessagesValid(responseMessages);
    }

    private static bool AreResponseMessagesValid(List<byte[]> responseMessages)
    {
        // invalid pages send normal responses but don't contain any time data
        return !(responseMessages.Count == 2 && responseMessages[1].AsSpan().EndsWith(PayloadEndForInvalidInput));
    }

    /// <summary>The complete messages of the answer as UTF-8 bytes, each one put together from its parts.</summary>
    private async Task<List<byte[]>> ReadResponseMessagesAsync(string externalID, CancellationToken cancellationToken)
    {
        string initialMessage = s_initiaL_MESSAGE_TEMPLATE.Replace(EXTERNAL_ID_PLACEHOLDER_KEY, externalID);
        string baseUrl = await GetCorrectWebSocketURLAsync(initialMessage, cancellationToken);

        using IWebSocketClient webSocketClient = await ConnectWithRetryAsync(new Uri(string.Format(WEBSOCKET_URL_TEMPLATE, baseUrl)), cancellationToken);

        byte[] bytesToSend = Encoding.UTF8.GetBytes(initialMessage);
        var arraySegment = new ArraySegment<byte>(bytesToSend);
        await webSocketClient.SendAsync(arraySegment, WebSocketMessageType.Text, true, cancellationToken);

        List<byte[]> messages = [];
        byte[] buffer = ArrayPool<byte>.Shared.Rent(RECEIVE_BUFFER_SIZE);
        var message = new ArrayBufferWriter<byte>();

        try
        {
            while (webSocketClient.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result;
                message.ResetWrittenCount();

                do
                {
                    result = await webSocketClient.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken).ConfigureAwait(false);
                    message.Write(buffer.AsSpan(0, result.Count));
                }
                while (!result.EndOfMessage);

                byte[] completeMessage = message.WrittenSpan.ToArray();
                messages.Add(completeMessage);

                // Firebase doesn't close the socket or mark the end, so we check for the known ending to detect full payload.
                // Without this the next loop would get stuck forever at "ReceiveAsync"
                if (completeMessage.AsSpan().EndsWith(PayloadEndForInvalidInput)
                    || completeMessage.AsSpan().EndsWith(PayloadEndForValidInput))
                {
                    break;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return messages;
    }

    private async Task<string> GetCorrectWebSocketURLAsync(string initialMessage, CancellationToken cancellationToken)
    {
        string defaultUrl = string.Format(WEBSOCKET_URL_TEMPLATE, WEBSOCKET_DEFAULT_BASE_URL);

        using IWebSocketClient webSocketClient = await ConnectWithRetryAsync(new Uri(defaultUrl), cancellationToken);

        byte[] bytesToSend = Encoding.UTF8.GetBytes(initialMessage);
        var arraySegment = new ArraySegment<byte>(bytesToSend);
        await webSocketClient.SendAsync(arraySegment, WebSocketMessageType.Text, true, cancellationToken);

        byte[] buffer = new byte[1024];

        WebSocketReceiveResult result = await webSocketClient.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
        string textValue = Encoding.UTF8.GetString(buffer, 0, result.Count);
        Regex regex = getWebSocketBaseURLExtractionRegex();
        Match match = regex.Match(textValue);

        if (!match.Success)
        {
            throw new InvalidOperationException("WebSocket base URL could not be extracted from the Firebase response.");
        }

        return match.Value;
    }

    /// <summary>
    /// Firebase occasionally drops the connection during the TLS handshake. The HttpClient resilience
    /// pipeline does not cover WebSockets, so transient connect failures are retried here.
    /// A <see cref="System.Net.WebSockets.ClientWebSocket"/> can't be reused after a failed connect,
    /// hence a new client per attempt.
    /// </summary>
    private async Task<IWebSocketClient> ConnectWithRetryAsync(Uri uri, CancellationToken cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            IWebSocketClient webSocketClient = webSocketClientFactory.CreateWebSocketClient();

            try
            {
                await webSocketClient.ConnectAsync(uri, cancellationToken).ConfigureAwait(false);
                return webSocketClient;
            }
            catch (Exception exception) when (attempt < CONNECT_MAX_ATTEMPTS && IsTransientConnectException(exception, cancellationToken))
            {
                webSocketClient.Dispose();
                await Task.Delay(s_connectRetryBaseDelay * attempt, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                webSocketClient.Dispose();
                throw;
            }
        }
    }

    private static bool IsTransientConnectException(Exception exception, CancellationToken cancellationToken)
    {
        return !cancellationToken.IsCancellationRequested
            && exception is WebSocketException or HttpRequestException or IOException;
    }

    /// <summary>
    /// For some reason, the jumu'ah values provided by this API are always empty 
    /// and the jumuah values are found in the dhuhr values of friday. 
    /// This method makes fills all the jumu'ah values for each day with the Dhuhr value 
    /// of the next friday.. and other things. 
    /// </summary>
    private static void FixPrayerTimes(List<MyMosqPrayerTimesDTO> prayerTimes)
    {
        // replace "0:00" jumu'ah with NULL
        foreach (MyMosqPrayerTimesDTO day in prayerTimes)
        {
            if (day.Jumuah == new LocalTime(0, 0))
            {
                day.Jumuah = null;
            }

            if (day.Jumuah2 == new LocalTime(0, 0))
            {
                day.Jumuah2 = null;
            }
        }

        var fridays = prayerTimes
            .Where(x => x.Date.DayOfWeek == IsoDayOfWeek.Friday)
            .OrderBy(x => x.Date)
            .ToList();

        foreach (MyMosqPrayerTimesDTO day in prayerTimes)
        {
            // ">=" so that a friday counts as its own upcoming jumu'ah
            MyMosqPrayerTimesDTO nextFriday = fridays.FirstOrDefault(f => f.Date >= day.Date);

            if (nextFriday != null)
            {
                day.Jumuah ??= nextFriday.Dhuhr;
            }
        }
    }
}
