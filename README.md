<p align="center">
  <img src=".github/assets/banner.png" alt="CrowdMix — crowd-powered instant mix" width="100%" />
</p>

# CrowdMix

> A better Jellyfin Instant Mix, powered by the **listening crowd** — not just audio.

CrowdMix replaces Jellyfin's native Instant Mix with recommendations sourced from a real
listening population via Apple Music (with your own key) or [Deezer's public API](https://developers.deezer.com/api) (no key). Last.fm, the original source, gated every method behind a paid plan in late 2026. It's a deliberately
different bet from audio-embedding plugins like
[BetterMix](https://github.com/StergiosBinopoulos/jellyfin-plugin-bettermix)/Deej-AI:

| | CrowdMix (this) | Audio-embedding (Deej-AI/BetterMix) |
|---|---|---|
| Signal | **Collaborative filtering** — what real people play together | Audio spectrogram similarity |
| Closeness to Spotify's "magic" | High (same core signal) | Approximation |
| Setup cost | Optional API key, no scanning | Hours of GPU/CPU scanning |
| Long-tail / obscure tracks | Weaker (needs a catalog match) | Stronger |
| Privacy | Sends artist+title metadata only | Fully local |

The insight: the thing that makes commercial recommendations feel hand-picked is the
**wisdom of the crowd** ("people who played X also played Y"), which audio models can only
imitate. Deezer exposes that signal as an artist's radio and related artists; Apple Music as similar artists and top
songs. CrowdMix uses it for candidate generation,
then **re-ranks against your own library and play history** — mirroring the real
"retrieve then learned-rerank" architecture.

## How it works

1. **Match** — your seed track is normalized (case/accents/`feat.`/remaster noise stripped)
   and matched to the catalog by artist + title.
2. **Generate candidates** — from Deezer, the artist's radio, widened by related artists' top tracks
   when sparse; from Apple Music, the artist's top songs and those of similar artists.
3. **Intersect** — candidates are matched back against tracks **you actually own**.
4. **Re-rank** — a hybrid score fuses crowd similarity + genre/tag overlap + your play
   affinity + favorites, with a configurable per-artist cap so the seed artist can't
   dominate the mix.
5. **Fallback** — if a seed has no crowd match (obscure/long-tail), CrowdMix transparently
   returns Jellyfin's native mix, so you never get an empty playlist.

It also builds a per-user **CrowdMix Daily** playlist from your most-played tracks.

## Install

1. In Jellyfin: **Dashboard → Plugins → Repositories → Add**, URL:
   `https://raw.githubusercontent.com/johnpc/jellyfin-plugin-crowdmix/main/manifest.json`
2. **Catalog → CrowdMix → Install**, then restart Jellyfin.
3. **Dashboard → Plugins → CrowdMix** to tune the mix, and fill in the Apple Music fields
   ([steps](#getting-apple-music-credentials)) or leave them blank to use Deezer.

## Configuration

| Setting | Default | Purpose |
|---|---|---|
| Override native Instant Mix | on | Turn CrowdMix on/off without uninstalling |
| Fall back to native mix | on | Use native mix when no crowd match |
| Instant Mix size | 50 | Target tracks per mix |
| Crowd similarity weight | 1.0 | Influence of the radio/similar-artist rank |
| Tag/genre overlap weight | 0.4 | Reward candidates sharing the seed's genres |
| Play-history affinity weight | 0.3 | Reward tracks you play often |
| Favorite bonus weight | 0.25 | Reward favorited tracks |
| Max tracks per artist | 2 | Keep the mix varied |
| Daily mix | off | Build a per-user daily playlist |
| Apple Music Team ID, Key ID, Private key | blank | Your own credentials; [how to get them](#getting-apple-music-credentials) |
| Apple Music storefront | us | Which country's catalog to read |

### Getting Apple Music credentials

With these set, the crowd signal comes from Apple Music. Without them the plugin uses Deezer. Deezer's public API needs no key, but is reported to be closing in January 2027.

You need a paid [Apple Developer Program](https://developer.apple.com/programs/) membership, signed in
as the Account Holder or an Admin. An Apple Music subscription is not needed. One key works for all of
these plugins ([PopularTracks](https://github.com/johnpc/jellyfin-plugin-popular-tracks),
[CrowdMix](https://github.com/johnpc/jellyfin-plugin-crowdmix),
[CadenceConfig](https://github.com/johnpc/jellyfin-plugin-cadence-config)), so if you already made one,
reuse the same values.

1. **Copy your Team ID.** Open [Membership details](https://developer.apple.com/account#MembershipDetailsCard)
   and copy the 10-character **Team ID**.
2. **Register a Media ID.** Open [Identifiers](https://developer.apple.com/account/resources/identifiers/list),
   click **+**, choose **Media IDs** and click **Continue**. Enter any description (e.g. `Jellyfin`) and an
   identifier such as `media.com.example.jellyfin`. Turn on **MusicKit**, then click **Continue** and
   **Register**.
3. **Create the key.** Open [Keys](https://developer.apple.com/account/resources/authkeys/list), click **+**
   and enter a name. Tick **Media Services**, click **Configure** next to it, choose the Media ID from
   step 2 and click **Save**. Then click **Continue** and **Register**.
4. **Copy the Key ID and download the key.** The 10-character **Key ID** is shown under the key's name.
   Click **Download** to save the `.p8` file. Apple only lets you download it once, so keep a copy
   somewhere safe.
5. **Fill in the plugin settings.** In Jellyfin, open **Dashboard → Plugins → CrowdMix** and enter:

   | Field | Value |
   |---|---|
   | Team ID | From step 1 |
   | Key ID | From step 4 |
   | Private key | Everything in the `.p8` file, including the `BEGIN` and `END` lines (open it in a text editor) |
   | Storefront | The two letters after `music.apple.com/` in your country's Apple Music links, e.g. `us` or `gb` |

6. **Save.** The change applies right away, with no restart.

If it doesn't work, search the Jellyfin log for `Apple Music`. "private key could not be read" means the
`.p8` text is incomplete; status `401` means the Team ID, Key ID and key don't belong together,
or that the key is new: Apple can take a few minutes to accept one everywhere.

The key stays on your Jellyfin server, where it signs short-lived tokens. Apple's own instructions:
[media identifier](https://developer.apple.com/help/account/configure-app-capabilities/create-a-media-identifier-and-private-key/),
[private key](https://developer.apple.com/help/account/keys/create-a-private-key/).

## Development

```bash
dotnet build --configuration Release          # build the plugin
dotnet test  Jellyfin.Plugin.CrowdMix.Tests   # unit tests + coverage
```

Quality gates enforced in CI: `dotnet format`, strict build (`TreatWarningsAsErrors`),
≥80% line coverage, CRAP ≤15, ≤250 lines/file, Gherkin acceptance tests.

## License

MIT.
