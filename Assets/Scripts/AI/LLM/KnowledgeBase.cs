using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Reads the LLM AI's knowledge folder, StreamingAssets/AIData/LLM: Markdown and text files with rules, principles,
/// deck guides, opponent guides and phase guidance. See the README.md in that folder for what is loaded when.
/// Files and folders whose name starts with "_" are skipped (templates, and _sources folders with original guides).
/// Desktop builds only: on Android StreamingAssets can't be read as files, so nothing is loaded there.
/// </summary>
public static class KnowledgeBase
{
	public static string Root{
		get{ return Path.Combine(Application.streamingAssetsPath, "AIData", "LLM"); }
	}

	/// <summary>Files loaded by Load calls so far, relative to Root, for the log.</summary>
	public static readonly List<string> loadedFiles = new List<string>();

	/// <summary>
	/// Every .md and .txt file under Root/relativePath (a file or a folder, searched recursively), each under a
	/// heading with its path, sorted by path. Returns "" when nothing is there.
	/// </summary>
	public static string Load(string relativePath){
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

	/// <summary>Folder-safe version of a deck name, e.g. for decks/&lt;name&gt;.</summary>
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
