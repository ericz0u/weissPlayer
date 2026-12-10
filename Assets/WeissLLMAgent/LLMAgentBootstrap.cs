using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Plugs the LLM AI (AIVersion8) into the simulator without changing any of its files:
/// - Registers the decks in StreamingAssets/LLMAgent/LLMDecks.txt with AIManager's deck list as "Version 8", so they
///   appear in the AI deck menu. AIManager recognizes those decks but only creates AIs for versions 5-7, so it leaves
///   the player's AI empty for them.
/// - When a duel starts, attaches an AIVersion8 to an AI player whose deck is one of those. The player is already
///   waiting for its AI to be set and then calls AfterDeckCreated itself, so setup continues as normal.
/// - Adds a "Claude AI Settings" button to the Options screen.
/// Runs automatically through RuntimeInitializeOnLoadMethod; nothing has to be added to a scene.
/// </summary>
public static class LLMAgentBootstrap
{
	public const int Version = 8;
	private const string DeckListFile = "LLMDecks.txt";
	/// <summary>Prefix in LLMDecks.txt for AI scripts kept in StreamingAssets/LLMAgent/AIFiles.</summary>
	private const string OwnFilePrefix = "LLMAgent:";

	public static string DataRoot{
		get{ return Path.Combine(Application.streamingAssetsPath, "LLMAgent"); }
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Initialize(){
		SceneManager.sceneLoaded += (scene, mode) => OnSceneReady();
		// The first scene has already loaded by now (after its Awake calls, before its Start calls).
		OnSceneReady();
	}

	private static void OnSceneReady(){
		RegisterDecks();
		new GameObject("LLM Agent Bootstrap").AddComponent<Runner>();
	}

	/// <summary>
	/// Adds the LLM decks to AIManager.AIDeckList. Done on every scene load (after Awake, before Start) because
	/// AIManager.Startup rebuilds the list when the main menu singleton is created, and the main menu builds its AI
	/// deck dropdown from the list in Start.
	/// </summary>
	public static void RegisterDecks(){
		string path = Path.Combine(DataRoot, DeckListFile);
		if(File.Exists(path) == false){
			return;
		}
		AIManager.AIDeck deck = null;
		foreach(string raw in File.ReadAllLines(path)){
			string line = Regex.Split(raw, "//")[0].Trim();
			int space = line.IndexOf(' ');
			if(space < 0){
				continue;
			}
			string command = line.Substring(0, space);
			string value = line.Substring(space).Trim();
			if(command == "Deck"){
				deck = AIManager.AIDeckList.FirstOrDefault(d => d.deckName == value && d.versionNumber == Version);
				if(deck == null){
					deck = new AIManager.AIDeck{ deckName = value, versionNumber = Version };
					AIManager.AIDeckList.Add(deck);
				}
			}else if(deck != null && command == "Name"){
				deck.nickName = value;
			}else if(deck != null && command == "File"){
				deck.aiFilePath = value;
			}
		}
	}

	/// <summary>
	/// The AIManager.ReadAIFile name for an LLMDecks.txt File value. ReadAIFile reads StreamingAssets/AIData/[name].txt
	/// and resolves Include lines from AIData/Common, so a file in the mod's own folder is reached with a relative path.
	/// </summary>
	public static string AIFileName(string fileValue){
		if(fileValue != null && fileValue.StartsWith(OwnFilePrefix)){
			return "../LLMAgent/AIFiles/" + fileValue.Substring(OwnFilePrefix.Length).Trim();
		}
		return fileValue;
	}

	/// <summary>Short-lived object that does the per-scene work a frame later, once the scene's Start calls have run.</summary>
	private class Runner : MonoBehaviour
	{
		private IEnumerator Start(){
			yield return null;
			OptionsScreen options = FindObjectOfType<OptionsScreen>();
			if(options != null){
				LLMSettingsUI.AddButton(options);
			}
			// In a duel, AIManager.Start runs in the first frame. Keep checking for a few seconds in case a player is set up later.
			float until = Time.realtimeSinceStartup + 5f;
			while(Time.realtimeSinceStartup < until){
				foreach(Player player in FindObjectsOfType<Player>()){
					TryAttach(player);
				}
				yield return null;
			}
			Destroy(gameObject);
		}

		private static void TryAttach(Player player){
			if(player.ai != null || player.game == null || player.game.IsReplay || player.game.gameMode == GameManager.GameMode.Online){
				return;
			}
			MainMenuSingleton menu = MainMenuSingleton.instance;
			if(menu == null || (player.isAI == false && menu.forcePlayerToBeAI == false)){
				return;
			}
			// Same deck choice as AIManager: player 2 is the normal AI seat; player 1 is only an AI when forced.
			string deckName = player.isPlayer2 ? menu.aiDeckName : menu.myDeckName;
			// AIManager uses the last matching entry, so only attach when that entry is one of ours.
			AIManager.AIDeck chosen = AIManager.AIDeckList.LastOrDefault(d => d.deckName == deckName || d.nickName == deckName);
			if(chosen == null || chosen.versionNumber != Version){
				return;
			}
			AIVersion8 ai = player.gameObject.AddComponent<AIVersion8>();
			ai.AIFileLines = AIManager.ReadAIFile(AIFileName(chosen.aiFilePath));
			player.ai = ai;
			Debug.Log("[LLM Agent] Attached AIVersion8 for deck " + deckName + " using " + chosen.aiFilePath);
		}
	}
}
