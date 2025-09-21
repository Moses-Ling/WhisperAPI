using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WhisperAPI.Tests;

public class PromptBindingTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PromptBindingTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Transcriptions_Multipart_LongPrompt_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        using var form = new MultipartFormDataContent();
        var wav = CreateSilenceWav(seconds: 1);
        form.Add(new ByteArrayContent(wav), "file", "audio.wav");
        form.Add(new StringContent(new string('a', 2049)), "prompt");

        var resp = await client.PostAsync("/v1/audio/transcriptions", form);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var json = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Prompt too long", json);
    }

    [Fact]
    public async Task Transcriptions_Multipart_InitialPromptAlias_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        using var form = new MultipartFormDataContent();
        var wav = CreateSilenceWav(seconds: 1);
        form.Add(new ByteArrayContent(wav), "file", "audio.wav");
        form.Add(new StringContent(new string('b', 3000)), "initial_prompt");

        var resp = await client.PostAsync("/v1/audio/transcriptions", form);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var json = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Prompt too long", json);
    }

    [Fact]
    public async Task Transcriptions_Base64_LongPrompt_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var wav = CreateSilenceWav(seconds: 1);
        var body = new
        {
            audio = Convert.ToBase64String(wav),
            filename = "audio.wav",
            prompt = new string('c', 5000)
        };
        var resp = await client.PostAsJsonAsync("/v1/audio/transcriptions/base64", body);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var json = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Prompt too long", json);
    }

    [Fact]
    public async Task Transcriptions_Url_LongPrompt_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var body = new
        {
            url = "http://localhost/dummy.wav",
            prompt = new string('d', 3000)
        };
        var resp = await client.PostAsJsonAsync("/v1/audio/transcriptions/url", body);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var json = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Prompt too long", json);
    }

    private static byte[] CreateSilenceWav(int seconds = 1, int sampleRate = 16000)
    {
        int channels = 1;
        int bitsPerSample = 16;
        int bytesPerSample = bitsPerSample / 8;
        int numSamples = seconds * sampleRate;
        int subchunk2Size = numSamples * channels * bytesPerSample;
        int chunkSize = 36 + subchunk2Size;
        int byteRate = sampleRate * channels * bytesPerSample;
        short blockAlign = (short)(channels * bytesPerSample);

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true);

        // RIFF header
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(chunkSize);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));

        // fmt subchunk
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16); // Subchunk1Size for PCM
        bw.Write((short)1); // PCM
        bw.Write((short)channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write((short)bitsPerSample);

        // data subchunk
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(subchunk2Size);

        // samples (silence)
        for (int i = 0; i < numSamples * channels; i++)
        {
            bw.Write((short)0);
        }

        bw.Flush();
        return ms.ToArray();
    }
}

