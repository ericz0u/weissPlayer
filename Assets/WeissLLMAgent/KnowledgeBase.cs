using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Reads the LLM AI's knowledge folder, StreamingAssets/LLMAgent/Knowledge: Markdown and text files with rules, principles,
/// phase guidance, and per-set knowledge in sets/&lt;set&gt;/ with deck guides in sets/&lt;set&gt;/decks/&lt;deck&gt;/.
/// See the README.md in that folder for what is loaded when.
/// Files and folders whose name starts with "_" are skipped (templates, and _sources folders with original guides).
/// Desktop builds only: on Android StreamingAssets can't be read as files, so nothing is loaded there.
/// </summary>
public static class KnowledgeBase
{
	public static string Root{
		get{ return Path.Combine(Application.streamingAssetsPath, "LLMAgent", "Knowledge"); }
	}

	/// <summary>Files loaded by Load calls so far, relative to Root, for the log.</summary>
	public static readonly List<string> loadedFiles = new List<string>();

	/// <summary>
	/// Every .md and .txt file under Root/relativePath (a file or a folder, searched recursively), each under a
	/// heading with its path, sorted by path. Returns "" when nothing is there.
	/// </summary>
	public static string Load(string relativePath, string skipFolder = null){
		string full = Path.Combine(Root, relativePath);
		List<string> files = new List<string>();
		if(File.Exists(full)){
			files.Add(full);
		}else if(Directory.Exists(full)){
			files.AddRange(Directory.GetFiles(full, "*.*", SearchOption.AllDirectories)
				.Where(f => f.EndsWith(".md") || f.EndsWith(".txt")));
		}
		StringBuilder sb = new StringBuilder();
		foreach(string file in files.OrderBy(f => f)){
			string relative = file.Substring(Root.Length).TrimStart('/', '\\').Replace('\\', '/');
			if(relative.Split('/').Any(part => part.StartsWith("_"))){
				continue;
			}
			// e.g. a set's own files without the guides of every deck in it
			if(skipFolder != null && file.Substring(full.Length).Replace('\\', '/').Split('/').Reverse().Skip(1).Contains(skipFolder)){
				continue;
			}
			string text;
			try{
				text = File.ReadAllText(file).Trim();
			}catch(System.Exception e){
				Debug.LogWarning("KnowledgeBase: couldn't read " + file + ": " + e.Message);
				continue;
			}
			if(text.Length == 0){
				continue;
			}
			loadedFiles.Add(relative);
			sb.Append("## (").Append(relative).AppendLine(")").AppendLine(text).AppendLine();
		}
		return sb.ToString();
	}

	/// <summary>
	/// The sets a deck uses, most cards first: the part of each card ID before the "/" (ALL/S127-028 is set ALL).
	/// Sets with only a few cards (splashes, promos from another series) are left out.
	/// </summary>
	public static List<string> SetCodes(IEnumerable<string> cardIds){
		var counts = cardIds.Where(id => string.IsNullOrEmpty(id) == false && id.Contains("/"))
			.GroupBy(id => id.Substring(0, id.IndexOf('/')))
			.OrderByDescending(g => g.Count())
			.ToList();
		return counts.Where((g, i) => i == 0 || g.Count() >= 8).Select(g => g.Key).ToList();
	}

	/// <summary>
	/// The folder for a set, relative to Root: sets/&lt;code&gt; or sets/&lt;code&gt; &lt;anything&gt; (e.g. "sets/ALL Assault Lily"),
	/// matched case-insensitively. Null when there isn't one.
	/// </summary>
	public static string SetFolder(string code){
		string sets = Path.Combine(Root, "sets");
		if(string.IsNullOrEmpty(code) || Directory.Exists(sets) == false){
			return null;
		}
		foreach(string dir in Directory.GetDirectories(sets).OrderBy(d => d)){
			string name = Path.GetFileName(dir);
			if(name.StartsWith("_")){
				continue;
			}
			if(string.Equals(name, code, System.StringComparison.OrdinalIgnoreCase)
				|| name.StartsWith(code + " ", System.StringComparison.OrdinalIgnoreCase)){
				return "sets/" + name;
			}
		}
		return null;
	}

	/// <summary>The deck's folder, sets/&lt;set&gt;/decks/&lt;deck&gt;, in the first of the given sets that has one; null if none.</summary>
	public static string DeckFolderIn(IEnumerable<string> setCodes, string deckName){
		string deck = DeckFolder(deckName);
		if(deck == null){
			return null;
		}
		foreach(string code in setCodes){
			string set = SetFolder(code);
			if(set != null && Directory.Exists(Path.Combine(Root, set, "decks", deck))){
				return set + "/decks/" + deck;
			}
		}
		return null;
	}

	/// <summary>Folder-safe version of a deck name.</summary>
	public static string DeckFolder(string deckName){
		if(string.IsNullOrEmpty(deckName)){
			return null;
		}
		foreach(char c in Path.GetInvalidFileNameChars()){
			deckName = deckName.Replace(c, '_');
		}
		return deckName;
	}

	/// <summary>Rough token count (about 4 characters per token) for the log.</summary>
	public static int EstimateTokens(string text){
		return text == null ? 0 : text.Length / 4;
	}
}
