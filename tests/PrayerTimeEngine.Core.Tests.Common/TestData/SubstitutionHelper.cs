using System.Globalization;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using NodaTime;
using NSubstitute;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Data.JsonSerialization;
using PrayerTimeEngine.Core.Data.WebSocket.Interfaces;
using PrayerTimeEngine.Core.Domain.Calculators.Mosques.Mawaqit.Services;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Fazilet.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Fazilet.Services;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Services;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Semerkand.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Semerkand.Services;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Services;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.Mawaqit.Interfaces;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.MyMosq.Services;
using Refit;

namespace PrayerTimeEngine.Core.Tests.Common.TestData;

public class SubstitutionHelper
{
    private const string SEMERKAND_BASE_URL = @"https://semerkandtakvimi.com/api";
    private const string FAZILET_BASE_URL = @"https://backend.fazilettakvimi.com/content/public";
    private const string MUWAQQIT_BASE_URL = @"https://www.muwaqqit.com";
    private const string WAQTI_BASE_URL = @"https://api.waqti.app";

    public static ISemerkandApiService GetMockedSemerkandApiService()
    {
        static HttpResponseMessage HandleRequestFunc(HttpRequestMessage request)
        {
            Stream responseStream = request.RequestUri.AbsoluteUri switch
            {
                $"{SEMERKAND_BASE_URL}/countries" => File.OpenRead(Path.Combine(TestDataHelper.SEMERKAND_TEST_DATA_FILE_PATH, "Semerkand_TestCountriesData.txt")),
                $"{SEMERKAND_BASE_URL}/countries/3/cities" => File.OpenRead(Path.Combine(TestDataHelper.SEMERKAND_TEST_DATA_FILE_PATH, "Semerkand_TestCityData_Austria.txt")),
                $"{SEMERKAND_BASE_URL}/countries/2/cities" => File.OpenRead(Path.Combine(TestDataHelper.SEMERKAND_TEST_DATA_FILE_PATH, "Semerkand_TestCityData_Germany.txt")),
                $"{SEMERKAND_BASE_URL}/salaat-times?year=2023&cityId=197" => File.OpenRead(Path.Combine(TestDataHelper.SEMERKAND_TEST_DATA_FILE_PATH, "Semerkand_TestPrayerTimeData_20230729_Innsbruck.txt")),
                $"{SEMERKAND_BASE_URL}/salaat-times?year=2025&cityId=786" => File.OpenRead(Path.Combine(TestDataHelper.SEMERKAND_TEST_DATA_FILE_PATH, "Semerkand_TestPrayerTimeData_20250330_Leverkusen.txt")),
                _ => throw new Exception($"No response registered for URL: {request.RequestUri.AbsoluteUri}"),
            };

            return new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StreamContent(responseStream)
            };
        }

        var mockHttpMessageHandler = new MockHttpMessageHandler(HandleRequestFunc);
        var httpClient = new HttpClient(mockHttpMessageHandler) { BaseAddress = new Uri("https://semerkandtakvimi.com/api/") };

        return new SemerkandApiService(RestService.ForGenerated<ISemerkandApiClient>(httpClient, RefitJsonContext.Default));
    }

    public static IMuwaqqitApiService GetMockedMuwaqqitApiService()
    {
        static HttpResponseMessage HandleRequestFunc(HttpRequestMessage request)
        {
            Stream responseStream =
                request.RequestUri.AbsoluteUri switch
                {
                    $@"{MUWAQQIT_BASE_URL}/api2.json?d=2023-07-30&ln=11.4041024&lt=47.2692124&tz=Europe%2FVienna&fa=-12&ia=3.5&isn=-8&ea=-12" => File.OpenRead(Path.Combine(TestDataHelper.MUWAQQIT_TEST_DATA_FILE_PATH, "Muwaqqit_TestPrayerTimeData_20230730_Innsbruck_Config1.txt")),
                    $@"{MUWAQQIT_BASE_URL}/api2.json?d=2023-07-30&ln=11.4041024&lt=47.2692124&tz=Europe%2FVienna&fa=-7.5&ia=4.5&isn=-12&ea=-15.5" => File.OpenRead(Path.Combine(TestDataHelper.MUWAQQIT_TEST_DATA_FILE_PATH, "Muwaqqit_TestPrayerTimeData_20230730_Innsbruck_Config2.txt")),
                    $@"{MUWAQQIT_BASE_URL}/api2.json?d=2023-07-30&ln=11.4041024&lt=47.2692124&tz=Europe%2FVienna&fa=-4.5&ia=-12&isn=-12&ea=-12" => File.OpenRead(Path.Combine(TestDataHelper.MUWAQQIT_TEST_DATA_FILE_PATH, "Muwaqqit_TestPrayerTimeData_20230730_Innsbruck_Config3.txt")),
                    $@"{MUWAQQIT_BASE_URL}/api2.json?d=2023-07-30&ln=11.4041024&lt=47.2692124&tz=Europe%2FVienna&fa=-15&ia=-12&isn=-12&ea=-12" => File.OpenRead(Path.Combine(TestDataHelper.MUWAQQIT_TEST_DATA_FILE_PATH, "Muwaqqit_TestPrayerTimeData_20230730_Innsbruck_Config4.txt")),
                    _ => throw new Exception($"No response registered for URL: {request.RequestUri.AbsoluteUri}")
                };

            return new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StreamContent(responseStream)
            };
        }

        var mockHttpMessageHandler = new MockHttpMessageHandler(HandleRequestFunc);
        var httpClient = new HttpClient(mockHttpMessageHandler)
        {
            BaseAddress = new Uri(MUWAQQIT_BASE_URL)
        };

        return new MuwaqqitApiService(RestService.ForGenerated<IMuwaqqitApiClient>(httpClient, RefitJsonContext.Default));
    }

    /// <summary>
    /// Waqti answers a POST request, so the response is chosen by the request body (location,
    /// month and method) instead of the URL.
    /// </summary>
    public static IWaqtiApiService GetMockedWaqtiApiService()
    {
        static HttpResponseMessage HandleRequestFunc(HttpRequestMessage request)
        {
            if (request.Method != HttpMethod.Post
                || request.RequestUri.AbsoluteUri != $"{WAQTI_BASE_URL}/v1/prayer/times/month")
            {
                throw new Exception($"No response registered for {request.Method} {request.RequestUri.AbsoluteUri}");
            }

            string body = request.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            const string InnsbruckJuly2023 = @"{""latitude"":47.2692124,""longitude"":11.4041024,""elevation"":0,""timezone"":""Europe/Vienna"",""year"":2023,""month"":7,";

            Stream responseStream = body switch
            {
                InnsbruckJuly2023 + @"""method"":""Mwl2007""}" => File.OpenRead(Path.Combine(TestDataHelper.WAQTI_TEST_DATA_FILE_PATH, "Waqti_TestPrayerTimeData_202307_Innsbruck_Mwl2007.txt")),
                InnsbruckJuly2023 + @"""method"":""Diyanet""}" => File.OpenRead(Path.Combine(TestDataHelper.WAQTI_TEST_DATA_FILE_PATH, "Waqti_TestPrayerTimeData_202307_Innsbruck_Diyanet.txt")),
                // angle overrides for the derived times (Ghalas, Karaha, Asr Karaha, Ishtibak)
                InnsbruckJuly2023 + @"""method"":""Mwl2007"",""overrides"":{""fajrAngle"":4.5,""ishaaAngle"":-4.5}}" => File.OpenRead(Path.Combine(TestDataHelper.WAQTI_TEST_DATA_FILE_PATH, "Waqti_TestPrayerTimeData_202307_Innsbruck_Mwl2007_Fajr4.5_Ishaa-4.5.txt")),
                InnsbruckJuly2023 + @"""method"":""Mwl2007"",""overrides"":{""fajrAngle"":7.5,""ishaaAngle"":10}}" => File.OpenRead(Path.Combine(TestDataHelper.WAQTI_TEST_DATA_FILE_PATH, "Waqti_TestPrayerTimeData_202307_Innsbruck_Mwl2007_Fajr7.5_Ishaa10.txt")),
                _ => throw new Exception($"No response registered for request body: {body}")
            };

            return new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StreamContent(responseStream)
            };
        }

        var mockHttpMessageHandler = new MockHttpMessageHandler(HandleRequestFunc);
        var httpClient = new HttpClient(mockHttpMessageHandler)
        {
            BaseAddress = new Uri(WAQTI_BASE_URL)
        };

        return new WaqtiApiService(RestService.ForGenerated<IWaqtiApiClient>(httpClient, RefitJsonContext.Default));
    }

    public static IFaziletApiService GetMockedFaziletApiService()
    {
        static HttpResponseMessage HandleRequestFunc(HttpRequestMessage request)
        {
            Stream responseStream = request.RequestUri.AbsoluteUri switch
            {
                $@"{FAZILET_BASE_URL}/daily?districtId=232&lang=1" => File.OpenRead(Path.Combine(TestDataHelper.FAZILET_TEST_DATA_FILE_PATH, "Fazilet_TestCountriesData.txt")),
                $@"{FAZILET_BASE_URL}/cities-by-country?districtId=2" => File.OpenRead(Path.Combine(TestDataHelper.FAZILET_TEST_DATA_FILE_PATH, "Fazilet_TestCityData_Austria.txt")),
                $@"{FAZILET_BASE_URL}/cities-by-country?districtId=14" => File.OpenRead(Path.Combine(TestDataHelper.FAZILET_TEST_DATA_FILE_PATH, "Fazilet_TestCityData_Germany.txt")),
                $@"{FAZILET_BASE_URL}/daily?lang=2&districtId=92&date=2023-07-29" => File.OpenRead(Path.Combine(TestDataHelper.FAZILET_TEST_DATA_FILE_PATH, "Fazilet_TestPrayerTimeData_20230729_Innsbruck.txt")),
                $@"{FAZILET_BASE_URL}/daily?lang=2&districtId=2762&date=2025-03-30" => File.OpenRead(Path.Combine(TestDataHelper.FAZILET_TEST_DATA_FILE_PATH, "Fazilet_TestPrayerTimeData_20250330_Leverkusen.txt")),
                _ => throw new Exception($"No response registered for URL: {request.RequestUri.AbsoluteUri}"),
            };

            return new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StreamContent(responseStream)
            };
        }

        var mockHttpMessageHandler = new MockHttpMessageHandler(HandleRequestFunc);
        var httpClient = new HttpClient(mockHttpMessageHandler) { BaseAddress = new Uri(FAZILET_BASE_URL) };

        return new FaziletApiService(RestService.ForGenerated<IFaziletApiClient>(httpClient, RefitJsonContext.Default));
    }

    public static IMawaqitApiService GetMockedMawaqitApiService()
    {
        static HttpResponseMessage HandleRequestFunc(HttpRequestMessage request)
        {
            Stream responseStream =
                request.RequestUri.AbsoluteUri switch
                {
                    "https://mawaqit.net/de/hamza-koln" or "https://mawaqit.net/de/m/hamza-koln" => File.OpenRead(Path.Combine(TestDataHelper.MAWAQIT_TEST_DATA_FILE_PATH, "Mawaqit_ResponsePageContent_20240829_hamza-koln.txt")),
                    _ => throw new Exception($"No response registered for URL: {request.RequestUri.AbsoluteUri}")
                };

            return new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StreamContent(responseStream)
            };
        }

        var mockHttpMessageHandler = new MockHttpMessageHandler(HandleRequestFunc);
        var httpClient = new HttpClient(mockHttpMessageHandler)
        {
            BaseAddress = new Uri("https://mawaqit.net/de/")
        };

        return new MawaqitApiService(httpClient);
    }

    private const string WEB_SOCKET_MESSAGE_SEPARATOR_TEXT = "#CUSTOM-SEPARATOR#";

    public static IWebSocketClient GetMockedMyMosqWebSocketClient()
    {
        IWebSocketClient mockWebSocketClient = Substitute.For<IWebSocketClient>();

        mockWebSocketClient.SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                ArraySegment<byte> arraySegment = callInfo.Arg<ArraySegment<byte>>();
                string inputMessage = Encoding.UTF8.GetString(arraySegment.Array, arraySegment.Offset, arraySegment.Count);

                string filePath = Path.Combine(
                    TestDataHelper.MYMOSQ_TEST_DATA_FILE_PATH,
                    inputMessage.Contains("\"p\": \"/prayerTimes/1239\"")
                        ? "MyMosq_WebSocketMessage_20240830_1239.txt"
                        : "MyMosq_WebSocketMessage_20240830_InvalidMosqueID.txt");

                string fileContent = File.ReadAllText(filePath);
                var messages = new Queue<string>(fileContent.Split(WEB_SOCKET_MESSAGE_SEPARATOR_TEXT));

                mockWebSocketClient.ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
                    .Returns(callInfo =>
                    {
                        ArraySegment<byte> arraySegment = callInfo.Arg<ArraySegment<byte>>();
                        string message = messages.Dequeue();
                        byte[] byteArray = Encoding.UTF8.GetBytes(message);
                        Array.Copy(byteArray, arraySegment.Array, byteArray.Length);

                        return new WebSocketReceiveResult(count: byteArray.Length, messageType: WebSocketMessageType.Text, endOfMessage: true);
                    });

                return Task.CompletedTask;
            });

        mockWebSocketClient.State.Returns(WebSocketState.Open);

        return mockWebSocketClient;
    }

    public static MyMosqApiService GetMockedMyMosqApiService()
    {
        IWebSocketClient mockWebSocketClient = GetMockedMyMosqWebSocketClient();
        IWebSocketClientFactory mockWebSocketClientFactory = Substitute.For<IWebSocketClientFactory>();
        mockWebSocketClientFactory.CreateWebSocketClient().Returns(mockWebSocketClient);
        return new MyMosqApiService(mockWebSocketClientFactory);
    }

    public static ISystemInfoService GetMockedSystemInfoService(ZonedDateTime zonedDateTime)
    {
        ISystemInfoService mock = Substitute.For<ISystemInfoService>();
        mock.GetCurrentInstant().Returns(zonedDateTime.ToInstant());
        mock.GetCurrentZonedDateTime().Returns(zonedDateTime);
        mock.GetSystemTimeZone().Returns(zonedDateTime.Zone);
        mock.GetSystemCulture().Returns(CultureInfo.InvariantCulture);
        return mock;
    }
}
