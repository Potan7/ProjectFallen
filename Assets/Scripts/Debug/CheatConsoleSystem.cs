using System;
using System.Collections.Generic;
using System.Text;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using Potan.CoreUtils;
using Runtime.Game.Network;
using Runtime.Game.Card;
using Runtime.Lobby;
using Runtime.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace Debugging
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public sealed class CheatConsoleSystem : MonoBehaviour
    {
        [SerializeField] private TMP_InputField cheatInputField;
        [SerializeField] private TextMeshProUGUI cheatOutputText;
        [SerializeField] private GameObject cheatConsoleUI;
        
        private readonly Dictionary<string, Action<string>> _cheatCommands =
            new(StringComparer.OrdinalIgnoreCase);

        private void Awake()
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            gameObject.SetActive(false);
            return;
#else
            // 메인 메뉴가 다시 로드되어도 영구 콘솔은 하나만 유지한다.
            CheatConsoleSystem[] consoles = FindObjectsByType<CheatConsoleSystem>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < consoles.Length; i++)
            {
                if (consoles[i] == this)
                    continue;

                Destroy(gameObject);
                return;
            }

            DontDestroyOnLoad(gameObject);
            cheatInputField.onSubmit.AddListener(OnCheatInputSubmitted);
            
            RegisterCommands();
            cheatConsoleUI.SetActive(false);
#endif
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (cheatInputField != null)
                cheatInputField.onSubmit.RemoveListener(OnCheatInputSubmitted);
#endif
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject != null)
            {
                if (eventSystem.currentSelectedGameObject.TryGetComponent<TMP_InputField>(out var focusedInput)
                    && focusedInput.isFocused
                    && focusedInput != cheatInputField)
                {
                    return;
                }
            }
            // 디버그 기능이라 인풋 매니저를 사용하지 않고, 키보드 입력을 직접 체크합니다.
            if (Keyboard.current != null &&
                Keyboard.current.backquoteKey.wasReleasedThisFrame)
            {
                cheatConsoleUI.SetActive(!cheatConsoleUI.activeSelf);
                if (cheatConsoleUI.activeSelf)
                {
                    cheatInputField.text = string.Empty;
                    cheatInputField.Select();
                    cheatInputField.ActivateInputField();
                }
            }
#endif
        }

        private void RegisterCommands()
        {
            _cheatCommands["roll"] = RollDiceCheat;
            _cheatCommands["local"] = StartLocalCheat;
            _cheatCommands["give"] = GiveCardCheat;
            _cheatCommands["player"] = SwitchPlayerCheat;
            _cheatCommands["move"] = MovePlayerCheat;
            _cheatCommands["scenario"] = RunCardScenarioCheat;
            _cheatCommands["list"] = ListPlayersCheat;
            _cheatCommands["help"] = HelpCheat;
        }
        
        private void SetResultText(string message, Color color)
        {
            cheatOutputText.SetText(message);
            cheatOutputText.color = color;
        }

        private void OnCheatInputSubmitted(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return;

            // 첫 번째 공백에서 딱 2개로만 분리 [0]: 명령어, [1]: 인자 전체
            string[] parts = input.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            
            string args = parts.Length > 1 ? parts[1] : string.Empty;

            if (_cheatCommands.TryGetValue(parts[0], out Action<string> action))
            {
                action.Invoke(args);
                DevLog.Log($"Cheat Command: {parts[0]} with args: {args}");
            }
            else
            {
                SetResultText(ZString.Format("Command: {0} is not recognized.", parts[0]), Color.red);
            }
            
            cheatInputField.text = string.Empty;
            cheatInputField.Select();
            cheatInputField.ActivateInputField();
        }

        #region Cheat Command Implementations
        private void RollDiceCheat(string args)
        {
            if (string.IsNullOrEmpty(args) || !int.TryParse(args, out int diceValue) || diceValue < 1 || diceValue > 6)
            {
                SetResultText("Invalid dice value. Please enter a number between 1 and 6.", Color.red);
                return;
            }

            NetworkGameManager networkGameManager =
                FindFirstObjectByType<NetworkGameManager>();
            if (networkGameManager == null)
            {
                SetResultText("RollDice command can only be used during a game.", Color.red);
                return;
            }

            // 실제 결과는 기존 ServerRpc와 서버 턴/제어권 검증을 그대로 통과한다.
            if (!networkGameManager.RequestDebugDiceRollFromLocalPlayer(diceValue))
            {
                SetResultText("Failed to submit the forced dice request.", Color.red);
                return;
            }

            SetResultText(
                ZString.Format("Forced dice request submitted: {0}.", diceValue),
                Color.green);
        }

        private void StartDiceTestScenario(NetworkGameManager gameManager)
        {
            void OnCompleted(bool succeeded, string message)
            {
                gameManager.DebugDiceScenarioCompleted -= OnCompleted;
                SetResultText(message, succeeded ? Color.green : Color.red);
            }

            gameManager.DebugDiceScenarioCompleted += OnCompleted;
            if (!gameManager.RequestDebugDiceTestScenario())
            {
                gameManager.DebugDiceScenarioCompleted -= OnCompleted;
                SetResultText(
                    "Dice test can only be started by the local host during a game.",
                    Color.red);
                return;
            }

            SetResultText("Running dice test: single, multiple and card adjustment...", Color.white);
        }
        
        private void StartLocalCheat(string args)
        {
            int playerCount = 2;
            if (!string.IsNullOrWhiteSpace(args) && 
                !int.TryParse(args, out playerCount) || playerCount < 2)
            {
                SetResultText("Invalid player count. Please enter a number greater than or equal to 2.", Color.red);
                return;
            }

            LobbyNetworkManager lobbyNetworkManager =
                FindFirstObjectByType<LobbyNetworkManager>();
            if (lobbyNetworkManager == null)
            {
                SetResultText("StartLocal command can only be used in the lobby.", Color.red);
                return;
            }

            if (!lobbyNetworkManager.IsServerInitialized)
            {
                SetResultText("Only the host can start a local hotseat game.", Color.red);
                return;
            }

            if (!lobbyNetworkManager.LoadLocalHotseatGame(playerCount))
            {
                SetResultText("Failed to start local hotseat. Check the server log.", Color.red);
                return;
            }

            SetResultText(
                ZString.Format("Starting a local hotseat game with {0} players.", playerCount),
                Color.green);
        }

        private void GiveCardCheat(string args)
        {
            string namespaceId = args.Trim();
            if (string.IsNullOrWhiteSpace(namespaceId) ||
                namespaceId.Contains(' '))
            {
                SetResultText("Usage: give <namespace:id|localId>", Color.red);
                return;
            }

            if (!TryGetGameManager(out NetworkGameManager gameManager))
                return;

            if (!gameManager.RequestDebugGiveCardToLocalPlayer(namespaceId))
            {
                SetResultText(
                    ZString.Format(
                        "Unknown card ID or card catalog is not ready: {0}.",
                        namespaceId),
                    Color.red);
                return;
            }

            SetResultText(
                ZString.Format(
                    "Give-card request submitted: card {0}.",
                    namespaceId),
                Color.green);
        }

        private void SwitchPlayerCheat(string args)
        {
            if (!TryParseSingleInt(args, out int playerId) || playerId < 0)
            {
                SetResultText("Usage: switch_player <playerId>", Color.red);
                return;
            }

            if (!TryGetGameManager(out NetworkGameManager gameManager))
                return;

            if (!gameManager.TryDebugSwitchLocalPlayer(playerId))
            {
                SetResultText(
                    "Player switch is only available for a controlled local-hotseat player.",
                    Color.red);
                return;
            }

            SetResultText(
                ZString.Format("Local active player switched to {0}.", playerId),
                Color.green);
        }

        private void MovePlayerCheat(string args)
        {
            string[] values = args.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries);
            if (values.Length is < 1 or > 2 ||
                !int.TryParse(values[0], out int destination) ||
                destination < 0)
            {
                SetResultText("Usage: move <tileIndex> [playerId]", Color.red);
                return;
            }

            int playerId = -1;
            if (values.Length == 2 &&
                (!int.TryParse(values[1], out playerId) || playerId < 0))
            {
                SetResultText("Usage: move <tileIndex> [playerId]", Color.red);
                return;
            }

            if (!TryGetGameManager(out NetworkGameManager gameManager))
                return;

            if (!gameManager.RequestDebugMovePlayer(destination, playerId))
            {
                SetResultText("Failed to submit the move request.", Color.red);
                return;
            }

            int targetPlayerId =
                playerId >= 0 ? playerId : gameManager.DebugActivePlayerId;
            SetResultText(
                ZString.Format(
                    "Move request submitted: player {0} -> tile {1}.",
                    targetPlayerId,
                    destination),
                Color.green);
        }

        private void ListPlayersCheat(string args)
        {
            if (!string.IsNullOrWhiteSpace(args))
            {
                SetResultText("Usage: list", Color.red);
                return;
            }

            if (!TryGetGameManager(out NetworkGameManager gameManager))
                return;

            PlayerInfo[] players = gameManager.GetDebugPlayerInfos();
            if (players.Length == 0)
            {
                SetResultText("No players are registered.", Color.red);
                return;
            }

            var builder = ZString.CreateStringBuilder();
            builder.AppendLine("Player targets:");
            for (int i = 0; i < players.Length; i++)
            {
                PlayerInfo player = players[i];
                builder.Append(player.PlayerId);
                builder.Append(": ");
                builder.Append(player.PlayerName);

                if (player.PlayerId == gameManager.DebugCurrentTurnPlayerId)
                    builder.Append(" [turn]");
                if (player.PlayerId == gameManager.DebugActivePlayerId)
                    builder.Append(" [active]");
                if (gameManager.CanDebugControlPlayer(player.PlayerId))
                    builder.Append(" [controllable]");

                if (i < players.Length - 1)
                    builder.AppendLine();
            }

            SetResultText(builder.ToString(), Color.white);
        }

        private void RunCardScenarioCheat(string args)
        {
            string scenarioName = args.Trim();
            if (string.IsNullOrWhiteSpace(scenarioName) ||
                scenarioName.Contains(' '))
            {
                SetResultText("Usage: scenario <name>", Color.red);
                return;
            }

            if (string.Equals(scenarioName, "dice_test", StringComparison.OrdinalIgnoreCase))
            {
                if (TryGetGameManager(out NetworkGameManager diceTestGameManager))
                    StartDiceTestScenario(diceTestGameManager);
                return;
            }

            NetworkGameManager gameManager =
                FindFirstObjectByType<NetworkGameManager>();
            if (gameManager != null)
            {
                SubmitCardScenario(gameManager, scenarioName);
                return;
            }

            LobbyNetworkManager lobbyManager =
                FindFirstObjectByType<LobbyNetworkManager>();
            if (lobbyManager == null)
            {
                SetResultText(
                    "Scenario command can only be used in the lobby or during a game.",
                    Color.red);
                return;
            }

            if (!lobbyManager.IsServerInitialized)
            {
                SetResultText("Only the host can start a scenario.", Color.red);
                return;
            }

            if (Resources.Load<TextAsset>($"CardScenarios/{scenarioName}") == null &&
                Resources.Load<TextAsset>($"CardScenarioSuites/{scenarioName}") == null)
            {
                SetResultText($"Scenario not found: {scenarioName}", Color.red);
                return;
            }

            if (!lobbyManager.LoadGameSceneForScenario())
            {
                SetResultText(
                    "Failed to start the scenario game. Check connections and card catalogs.",
                    Color.red);
                return;
            }

            SetResultText(
                ZString.Format("Starting scenario from lobby: {0}...", scenarioName),
                Color.white);
            RunCardScenarioAfterLaunchAsync(scenarioName).Forget();
        }

        private void SubmitCardScenario(
            NetworkGameManager gameManager,
            string scenarioName)
        {
            void OnCompleted(bool succeeded, string message)
            {
                gameManager.DebugScenarioCompleted -= OnCompleted;
                SetResultText(message, succeeded ? Color.green : Color.red);
            }

            gameManager.DebugScenarioCompleted += OnCompleted;
            if (!gameManager.RequestDebugRunCardScenario(scenarioName))
            {
                gameManager.DebugScenarioCompleted -= OnCompleted;
                SetResultText(
                    "Card scenarios can only be run by the local host.",
                    Color.red);
                return;
            }

            SetResultText(
                ZString.Format("Running scenario: {0}...", scenarioName),
                Color.white);
        }

        private async UniTask RunCardScenarioAfterLaunchAsync(string scenarioName)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline)
            {
                NetworkGameManager gameManager =
                    FindFirstObjectByType<NetworkGameManager>();
                if (gameManager != null &&
                    gameManager.IsLocalHost &&
                    gameManager.DebugCurrentTurnPlayerId >= 0)
                {
                    SubmitCardScenario(gameManager, scenarioName);
                    return;
                }

                await UniTask.Yield();
            }

            SetResultText(
                $"Timed out waiting to run scenario: {scenarioName}",
                Color.red);
        }

        private void HelpCheat(string args)
        {
            var builder = ZString.CreateStringBuilder();
            foreach (var pair in _cheatCommands)
            {
                builder.Append(pair.Key);
                builder.Append(", ");
            }

            SetResultText(builder.ToString(), Color.white);
        }

        #endregion

        private bool TryGetGameManager(out NetworkGameManager gameManager)
        {
            gameManager = FindFirstObjectByType<NetworkGameManager>();
            if (gameManager != null)
                return true;

            SetResultText("This command can only be used during a game.", Color.red);
            return false;
        }

        private static bool TryParseSingleInt(string args, out int value)
        {
            value = default;
            string[] values = args.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries);
            return values.Length == 1 && int.TryParse(values[0], out value);
        }
    }
#else
    public sealed class CheatConsoleSystem : MonoBehaviour
    {
        private void Awake()
        {
            gameObject.SetActive(false);
        }
    }
#endif
}
