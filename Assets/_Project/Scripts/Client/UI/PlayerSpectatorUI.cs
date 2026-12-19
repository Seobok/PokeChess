using System.Linq;
using UnityEngine;
using PokeChess.Core.Match;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private const float SpectatorRowGap = 2;

        private RectTransform sidebar, spectatorBanner;
        private UnityEngine.UI.Text hudPlayers, spectatorCaption;
        private UnityEngine.UI.Button spectatorReturn;
        private Sprite spectatorSelected, spectatorEliminated, opponentArrow;
        private readonly Sprite[] spectatorAvatars = new Sprite[8];

        private sealed class ProfileRow
        {
            public RectTransform Rect;
            public Vector2 FirstPosition;
            public Sprite DefaultSprite;
            public UnityEngine.UI.Image Background, Avatar, Arrow, Track, HP;
            public UnityEngine.UI.Image DraftBadge;
            public UnityEngine.UI.Text Name, State, Health, Damage, Status;
            public UnityEngine.UI.Button Button;
            public int PreviousHP, DamageValue;
            public float DamageUntil;
        }

        private static Sprite LoadSpectatorSprite(string name) => Resources.Load<Sprite>("PlayerSpectator/Spectator" + name);

        private void BuildSpectatorHud()
        {
            spectatorSelected = LoadSpectatorSprite("RowSelected");
            spectatorEliminated = LoadSpectatorSprite("RowEliminated");
            opponentArrow = LoadSpectatorSprite("OpponentArrow");
            for (int i = 0; i < spectatorAvatars.Length; i++)
                spectatorAvatars[i] = LoadSpectatorSprite($"Avatar{i + 1:00}");

            sidebar = UiPrefab.Instantiate("PlayerSidebar", canvasRect, itemFont);
            hudPlayers = UiPrefab.Get<UnityEngine.UI.Text>(sidebar, "PlayerListHeader/PlayerCount");
            spectatorBanner = UiPrefab.Instantiate("SpectatorBanner", canvasRect, itemFont);
            spectatorCaption = UiPrefab.Get<UnityEngine.UI.Text>(spectatorBanner, "WatchBanner/WatchCaption");
            spectatorReturn = UiPrefab.Bind(spectatorBanner, "ReturnToOwnBoard", () =>
            {
                if (eliminationDismissed) ExitResults();
                else RequestPlayerView(IsOnlineMatch ? onlineService.LocalMatchState.playerId : "p1");
            });
            BuildCombatDamageSidebar();
        }

        private ProfileRow BuildProfileRow(string id, int hp, int avatarIndex)
        {
            var rect = UiPrefab.Instantiate("PlayerProfileRow", sidebar, itemFont);
            rect.name = "Profile_" + id;
            var button = rect.GetComponent<UnityEngine.UI.Button>();
            button.onClick.AddListener(() => RequestPlayerView(id));
            var background = rect.GetComponent<UnityEngine.UI.Image>();
            var avatar = UiPrefab.Get<UnityEngine.UI.Image>(rect, "Avatar");
            avatar.sprite = spectatorAvatars[avatarIndex];

            var row = new ProfileRow
            {
                Rect = rect,
                FirstPosition = rect.anchoredPosition,
                Background = background,
                DefaultSprite = background.sprite,
                Button = button,
                PreviousHP = hp,
                Track = UiPrefab.Get<UnityEngine.UI.Image>(rect, "HPTrack"),
                HP = UiPrefab.Get<UnityEngine.UI.Image>(rect, "HPTrack/HPFill"),
                Avatar = avatar,
                Arrow = UiPrefab.Get<UnityEngine.UI.Image>(rect, "WatchArrow"),
                Name = UiPrefab.Get<UnityEngine.UI.Text>(rect, "Name"),
                State = UiPrefab.Get<UnityEngine.UI.Text>(rect, "Status"),
                Health = UiPrefab.Get<UnityEngine.UI.Text>(rect, "Health"),
                Damage = UiPrefab.Get<UnityEngine.UI.Text>(rect, "Damage"),
                Status = UiPrefab.Get<UnityEngine.UI.Text>(rect, "MatchStatus")
            };
            hudProfiles.Add(id, row);
            return row;
        }

        private void RenderProfileRow(string id, string name, int index, int avatarIndex, int hp, int maxHP, int level, int placement,
            bool eliminated, bool selected, bool selectable, bool opponent, string status)
        {
            if (!hudProfiles.TryGetValue(id, out var row))
                row = BuildProfileRow(id, hp, avatarIndex);
            row.Rect.anchorMin = row.Rect.anchorMax = new Vector2(.5f, 1);
            row.Rect.anchoredPosition = Vector2.down * (40 + row.Rect.rect.height * .5f + index * (row.Rect.rect.height + SpectatorRowGap));
            row.Background.sprite = eliminated ? spectatorEliminated : selected ? spectatorSelected : row.DefaultSprite;
            var draft = IsOnlineMatch ? onlineService.PublicState?.sharedDraft : Match?.SharedDraft;
            if (draft != null && draftPanel != null && row.DraftBadge == null)
                row.DraftBadge = DraftImage("DraftPlayerBadge", row.Avatar.transform, new Vector2(19, 19), new Vector2(-11, -12));
            if (row.DraftBadge != null)
            {
                row.DraftBadge.enabled = draft != null && !eliminated;
                if (row.DraftBadge.enabled) row.DraftBadge.sprite = draftPlayerBadges[avatarIndex];
            }
            row.Background.color = draft?.currentPlayer == id ? Color.Lerp(Color.white, DraftColors[avatarIndex], .24f) : Color.white;
            row.Avatar.color = eliminated ? new Color(.7f, .7f, .7f, .75f) : Color.white;
            row.Arrow.overrideSprite = opponent ? opponentArrow : null;
            row.Arrow.gameObject.SetActive(opponent || (selected && !eliminated));
            row.Button.interactable = selectable && !eliminated && !selected;
            row.Name.text = name;
            row.State.text = eliminated ? (placement > 0 ? $"{placement}위 탈락" : "탈락") : $"Lv. {level}";
            row.Health.text = $"{hp} HP";
            row.Health.gameObject.SetActive(!eliminated);
            row.HP.fillAmount = Mathf.Clamp01(hp / (float)Mathf.Max(1, maxHP));
            row.Status.text = status;
            row.Track.gameObject.SetActive(!eliminated);
            if (hp < row.PreviousHP)
            {
                row.DamageValue = row.PreviousHP - hp;
                row.DamageUntil = Time.unscaledTime + 1.5f;
            }
            row.PreviousHP = hp;
            row.Damage.text = Time.unscaledTime < row.DamageUntil ? "−" + row.DamageValue : "";
            row.Status.gameObject.SetActive(!eliminated && status.Length > 0 && row.Damage.text.Length == 0);
        }

        private void RenderSpectatorBanner(string watchedName, bool canReturn, bool shadow)
        {
            bool watching = eliminationDismissed &&
                (IsOnlineMatch ? onlineService.PublicState.phase != MatchPhase.Finished :
                    resultPresentationMatch == Match && Match.Phase != MatchPhase.Finished);
            // Keep the exit reachable over the shared draft and while switching targets.
            var parent = watching ? MatchLayer(MatchUiLayer.Modal) : canvasRect;
            if (spectatorBanner.parent != parent) spectatorBanner.SetParent(parent, false);
            spectatorBanner.gameObject.SetActive(watching || watchedName != null || shadow);
            spectatorCaption.text = watchedName == null ? "그림자 상대"
                : shadow ? watchedName + " 관전 · 그림자 상대" : watchedName + "의 보드 관전 중";
            if (watching && watchedName == null) spectatorCaption.text = "관전 중";
            ButtonText(spectatorReturn, watching ? "나가기" : "내 보드로");
            spectatorReturn.gameObject.SetActive(watching || watchedName != null && canReturn);
        }

        private void ClearSpectatorRows()
        {
            foreach (var row in hudProfiles.Values)
            {
                row.Rect.gameObject.SetActive(false);
                Destroy(row.Rect.gameObject);
            }
            hudProfiles.Clear();
        }

        private void RenderLocalSpectators(LocalPairBattle battle)
        {
            if (!ReferenceEquals(hudMatch, Match))
            {
                ClearSpectatorRows();
                hudMatch = Match;
            }
            var roster = Match.Players.ToArray();
            var ordered = roster.OrderByDescending(p => p.HP)
                .ThenBy(p => p.PlayerId == "p1" ? 0 : p.IsEliminated ? 2 : 1).ToArray();
            hudPlayers.text = "";
            float rowHeight = 51;
            sidebar.sizeDelta = new Vector2(sidebar.sizeDelta.x, 48 + roster.Length * rowHeight + Mathf.Max(0, roster.Length - 1) * SpectatorRowGap);
            bool combat = Match.Phase.IsBattlePhase() && battle != null;
            string opponent = combat && !battle.IsWild
                ? battle.Pairing.OpponentOf(localViewedPlayerId) : null;
            for (int i = 0; i < ordered.Length; i++)
            {
                var player = ordered[i];
                RenderProfileRow(player.PlayerId, player.PlayerId == "p1" ? "나" : player.PlayerId.ToUpperInvariant(),
                    i, System.Array.IndexOf(roster, player), player.HP, player.MaxHP, player.Level, player.FinalPlacement ?? 0,
                    player.IsEliminated, player.PlayerId == localViewedPlayerId, Match.Phase != MatchPhase.Finished,
                    player.PlayerId == opponent, "");
            }
            RefreshCombatDamageSidebar();
            RenderSpectatorBanner(localViewedPlayerId == "p1" ? null : localViewedPlayerId.ToUpperInvariant(),
                !Player.IsEliminated, combat && battle.IsShadow);
        }

        private void RenderOnlineSpectators(OwnerMatchState owner, PublicMatchState match, bool synchronized, CombatFrame frame)
        {
            var roster = match.players;
            string watched = onlineService.WatchingPlayerId;
            var ordered = roster.OrderByDescending(p => p.hp)
                .ThenBy(p => p.id == owner.playerId ? 0 : p.eliminated ? 2 : 1).ToArray();
            hudPlayers.text = "";
            float rowHeight = 51;
            sidebar.sizeDelta = new Vector2(sidebar.sizeDelta.x, 48 + roster.Length * rowHeight + Mathf.Max(0, roster.Length - 1) * SpectatorRowGap);
            bool combat = match.phase.IsBattlePhase() && frame != null && frame.round == match.round;
            // A previous board's frame can still be present while changing spectators.
            string opponent = combat && !frame.wild && synchronized
                ? (frame.one == watched ? frame.two : !frame.shadow && frame.two == watched ? frame.one : null)
                : null;
            for (int i = 0; i < ordered.Length; i++)
            {
                var player = ordered[i];
                string status = player.disconnected ? "연결 끊김" : "";
                RenderProfileRow(player.id, player.id == owner.playerId ? "나" : PlayerLabel(player.id, owner.playerId),
                    i, System.Array.IndexOf(roster, player), player.hp, player.maxHP, player.level, player.placement, player.eliminated,
                    player.id == watched, synchronized && match.phase != MatchPhase.Finished, player.id == opponent, status);
            }
            RefreshCombatDamageSidebar();
            RenderSpectatorBanner(watched == owner.playerId ? null : PlayerLabel(watched, owner.playerId),
                synchronized && !owner.eliminated, combat && frame.shadow);
        }
    }
}
