using System.Net;
using EverDriveUpdater.Models;

namespace EverDriveUpdater.Helpers;

public class HttpHelper
{
    private static HttpHelper INSTANCE;
    private readonly HttpClient client;

    private HttpHelper()
    {
        this.client = new HttpClient { Timeout = TimeSpan.FromSeconds(100) };
        this.client.DefaultRequestHeaders.UserAgent.ParseAdd("edupdate/" + Program.VERSION);
    }

    public static HttpHelper Instance => INSTANCE ??= new HttpHelper();

    public string GetString(string url)
    {
        try
        {
            using HttpResponseMessage response = this.client.GetAsync(url).GetAwaiter().GetResult();

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new UserException($"Not found on the firmware server: {url}");
            }

            response.EnsureSuccessStatusCode();

            return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new UserException($"Could not reach {url}: {e.Message}");
        }
    }

    /// <summary>Downloads to a ".part" file and renames it, so a broken download never leaves a half-written file.</summary>
    public void DownloadFile(string url, string outputPath)
    {
        string partial = outputPath + ".part";
        bool showProgress = !Console.IsOutputRedirected;

        try
        {
            using (HttpResponseMessage response = this.client
                       .GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    throw new UserException($"Not found on the firmware server: {url}");
                }

                response.EnsureSuccessStatusCode();

                long total = response.Content.Headers.ContentLength ?? -1;
                long read = 0;
                long shown = -1;
                byte[] buffer = new byte[81920];

                using Stream input = response.Content.ReadAsStream();
                using (FileStream output = File.Create(partial))
                {
                    int count;

                    while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        output.Write(buffer, 0, count);
                        read += count;

                        long percent = total > 0 ? read * 100 / total : 0;

                        if (showProgress && total > 0 && percent != shown)
                        {
                            shown = percent;
                            Console.Write($"\r  {percent,3}% of {total / 1024.0:N0} KB");
                        }
                    }
                }

                if (showProgress && total > 0)
                {
                    Console.Write("\r" + new string(' ', 40) + "\r");
                }

                if (total > 0 && read != total)
                {
                    throw new UserException($"Download of {url} was cut short ({read} of {total} bytes).");
                }
            }

            File.Move(partial, outputPath, true);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            throw new UserException($"Download of {url} failed: {e.Message}");
        }
        finally
        {
            if (File.Exists(partial))
            {
                File.Delete(partial);
            }
        }
    }
}
