using System.Collections;
using System.Collections.Generic;
using System.IO;
using Steamworks;
using UnityEngine;

namespace LiveryPack;

/// <summary>Subscribes to the picked Workshop liveries, one a second, through the game's own connection to Steam.</summary>
internal sealed class Workshop : MonoBehaviour
{
    private const int GiveUpAfter = 5;

    private Callback<ItemInstalled_t> installed;
    private CallResult<RemoteStorageSubscribePublishedFileResult_t> answer;

    private IEnumerator Start()
    {
        using var stream = new StreamReader(typeof(Workshop).Assembly.GetManifestResourceStream("workshop.txt"));
        // Outside the game's folder, because it is about the player's Steam account and not about this installation.
        string donePath = Path.Combine(Application.persistentDataPath, "LiveryPack-subscribed.txt");
        List<ulong> left = Picks.Left(stream.ReadToEnd(), donePath);
        if (left.Count == 0) yield break;
        while (!SteamManager.ClientInitialized) yield return new WaitForSecondsRealtime(1f);

        installed = Callback<ItemInstalled_t>.Create(item => { if (item.m_unAppID == SteamUtils.GetAppID()) Plugin.ReadListAgain(); });
        answer = CallResult<RemoteStorageSubscribePublishedFileResult_t>.Create();
        Plugin.Log.LogInfo($"Subscribing to {left.Count} Workshop liveries.");
        int added = 0, failures = 0;
        foreach (ulong id in left)
        {
            var item = new PublishedFileId_t(id);
            bool had = (SteamUGC.GetItemState(item) & (uint)EItemState.k_EItemStateSubscribed) != 0, fine = had;
            if (!had)
            {
                EResult? result = null;
                answer.Set(SteamUGC.SubscribeItem(item), (reply, lost) => result = lost ? EResult.k_EResultIOFailure : reply.m_eResult);
                float until = Time.realtimeSinceStartup + 20f;
                while (result == null && Time.realtimeSinceStartup < until) yield return null;
                fine = result == EResult.k_EResultOK;
                if (!fine) Plugin.Log.LogWarning($"Steam did not subscribe to {id}: {result?.ToString() ?? "no answer"}. Tried again at the next start.");
                yield return new WaitForSecondsRealtime(1f);
            }
            if (fine)
            {
                File.AppendAllText(donePath, id + "\n");
                failures = 0;
                if (!had) added++;
            }
            else if (++failures == GiveUpAfter) break;
        }
        Plugin.Log.LogInfo($"Subscribed to {added} Workshop liveries. Steam downloads them now, and they join the lists as they arrive.");
        Plugin.ReadListAgain();
    }

    private void OnDestroy()
    {
        installed?.Dispose();
        answer?.Dispose();
    }
}
