using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Claude AI settings (API key, workspace ID, models, effort, thinking window), opened from a "Claude AI Settings"
/// button that LLMAgentBootstrap adds to the Options screen. The window is built at runtime the same way the
/// simulator's Language Tools window is: a full-screen panel laid out with anchors, using copies of the Options
/// screen's own buttons, so no scene changes are needed. The active choice in each row shows as a greyed-out button.
/// </summary>
public class LLMSettingsUI : MonoBehaviour
{
	private Button template;
	private TMP_FontAsset font;

	private TMP_InputField keyField;
	private TMP_InputField workspaceField;
	private Button save, test, remove;
	private TMP_Text status;
	private Button[] modelButtons, effortButtons, executorButtons, showButtons;
	private bool testing = false;
	private string message = "";

	private static readonly string[] ModelLabels = { "Opus 5.5", "Sonnet 5.5" };
	private static readonly string[] ExecutorLabels = { "Sonnet 5.5", "Haiku 4.5", "Off" };

	/// <summary>Adds the "Claude AI Settings" button below Language Tools on the Options screen.</summary>
	public static void AddButton(OptionsScreen screen){
		if(screen == null || screen.mainMenuButton == null){
			Debug.LogWarning("[LLM Agent] Options screen layout changed; Claude AI settings button not added.");
			return;
		}
		Canvas canvas = screen.mainMenuButton.GetComponentInParent<Canvas>().rootCanvas;
		// Copy the Language Tools button when it's there (same size and style), otherwise the Main Menu button.
		Button source = canvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "LanguageToolsButton") ?? screen.mainMenuButton;
		Button button = Instantiate(source, source.transform.parent, false);
		button.name = "LLMSettingsButton";
		button.onClick = new Button.ButtonClickedEvent();
		button.onClick.AddListener(() => Open(screen));
		button.interactable = true;
		TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
		if(label != null){
			label.text = "Claude AI Settings";
		}
		UIObjectScalerType2 scaler = button.GetComponent<UIObjectScalerType2>();
		if(scaler != null){
			// Language Tools sits at y 0.76-0.815 in the right column and Main Menu at 0.92: this is the free slot between.
			scaler.topLeftCorner = new Vector2(0.65f, 0.835f);
			scaler.size = new Vector2(0.22f, 0.055f);
		}
	}

	public static void Open(OptionsScreen screen){
		Canvas canvas = screen.mainMenuButton.GetComponentInParent<Canvas>().rootCanvas;
		GameObject obj = new GameObject("Claude AI Settings", typeof(RectTransform), typeof(Image), typeof(LLMSettingsUI));
		obj.transform.SetParent(canvas.transform, false);
		Stretch((RectTransform)obj.transform, Vector2.zero, Vector2.one);
		obj.GetComponent<Image>().color = new Color(0.055f, 0.075f, 0.11f, 0.98f);
		LLMSettingsUI window = obj.GetComponent<LLMSettingsUI>();
		window.template = screen.mainMenuButton;
		TMP_Text templateLabel = screen.mainMenuButton.GetComponentInChildren<TMP_Text>(true);
		window.font = templateLabel == null ? TMP_Settings.defaultFontAsset : templateLabel.font;
		window.Build();
	}

	private void Build(){
		Label("Claude AI", new Vector2(.04f, .9f), new Vector2(.6f, .98f), 36);
		MakeButton("Back", new Vector2(.84f, .9f), new Vector2(.97f, .97f), () => Destroy(gameObject));
		Label("Used by the AI decks marked (LLM) in the AI deck menu. Your API key is saved on this computer only.",
			new Vector2(.04f, .84f), new Vector2(.96f, .9f), 18);

		// Left column: key and workspace
		Label("API key", new Vector2(.04f, .76f), new Vector2(.48f, .82f), 26);
		keyField = TextField("Paste your API key (sk-ant-...)", true, new Vector2(.04f, .69f), new Vector2(.48f, .75f));
		workspaceField = TextField("Workspace ID (only if needed)", false, new Vector2(.04f, .62f), new Vector2(.48f, .68f));
		save = MakeButton("Save", new Vector2(.04f, .54f), new Vector2(.18f, .6f), SaveKey);
		test = MakeButton("Test", new Vector2(.19f, .54f), new Vector2(.33f, .6f), TestKey);
		remove = MakeButton("Remove", new Vector2(.34f, .54f), new Vector2(.48f, .6f), RemoveKey);
		status = Label("", new Vector2(.04f, .38f), new Vector2(.48f, .53f), 18);
		MakeButton("Open game reports folder", new Vector2(.04f, .24f), new Vector2(.34f, .3f), OpenReports);

		// Right column: models and display
		Label("Gameplan model", new Vector2(.52f, .76f), new Vector2(.96f, .82f), 26);
		modelButtons = Row(ModelLabels, .69f, .75f, i => ClaudePlanner.model = ClaudePlanner.Models[i]);
		Label("Thinking effort (higher is slower and costs more)", new Vector2(.52f, .61f), new Vector2(.96f, .67f), 20);
		effortButtons = Row(ClaudePlanner.Efforts, .54f, .6f, i => ClaudePlanner.effort = ClaudePlanner.Efforts[i]);
		Label("Main phase and attacks", new Vector2(.52f, .46f), new Vector2(.96f, .52f), 26);
		executorButtons = Row(ExecutorLabels, .39f, .45f, i => ClaudePlanner.executorModel = ClaudePlanner.ExecutorModels[i]);
		Label("Thinking window in games (F9 also shows or hides it)", new Vector2(.52f, .31f), new Vector2(.96f, .37f), 20);
		showButtons = Row(new[]{ "turn on", "turn off" }, .24f, .3f, i => LLMThoughtsWindow.ShowByDefault = i == 0);

		keyField.onValueChanged.AddListener(_ => Refresh());
		workspaceField.onValueChanged.AddListener(_ => Refresh());
		keyField.onSubmit.AddListener(_ => SaveKey());
		workspaceField.onSubmit.AddListener(_ => SaveKey());
		Refresh();
	}

	private void Refresh(){
		bool hasTyped = keyField.text.Trim().Length > 0;
		bool hasKey = string.IsNullOrEmpty(ClaudePlanner.GetApiKey()) == false;
		save.interactable = hasTyped || workspaceField.text.Trim().Length > 0;
		test.interactable = (hasTyped || hasKey) && testing == false;
		remove.interactable = ClaudePlanner.HasSavedKey() || ClaudePlanner.GetWorkspaceId().Length > 0;
		test.GetComponentInChildren<TMP_Text>().text = testing ? "Testing..." : "Test";
		status.text = "API key: " + KeyStatus() + (message.Length > 0 ? "\n" + message : "");
		Select(modelButtons, System.Array.IndexOf(ClaudePlanner.Models, ClaudePlanner.model));
		Select(effortButtons, System.Array.IndexOf(ClaudePlanner.Efforts, ClaudePlanner.effort));
		Select(executorButtons, System.Array.IndexOf(ClaudePlanner.ExecutorModels, ClaudePlanner.executorModel));
		Select(showButtons, LLMThoughtsWindow.ShowByDefault ? 0 : 1);
	}

	private static void Select(Button[] buttons, int selected){
		for(int i = 0; i < buttons.Length; i++){
			buttons[i].interactable = i != selected;
		}
	}

	private void SaveKey(){
		string key = CleanKey(keyField.text);
		string workspace = CleanKey(workspaceField.text);
		if(key.Length == 0 && workspace.Length == 0){
			return;
		}
		message = "";
		if(key.Length > 0){
			ClaudePlanner.SaveApiKey(key);
			keyField.text = "";
			message = key.StartsWith("sk-ant-") ? "Key saved. " : "Saved, but Anthropic keys usually start with sk-ant-. ";
		}
		if(workspace.Length > 0){
			ClaudePlanner.SaveWorkspaceId(workspace);
			workspaceField.text = "";
			message += "Workspace saved. ";
		}
		message += "Press Test to check it.";
		Refresh();
	}

	private void TestKey(){
		// Test what's typed if there is something, otherwise the saved key.
		string key = keyField.text.Trim().Length > 0 ? CleanKey(keyField.text) : ClaudePlanner.GetApiKey();
		string workspace = workspaceField.text.Trim().Length > 0 ? CleanKey(workspaceField.text) : ClaudePlanner.GetWorkspaceId();
		testing = true;
		message = "";
		Refresh();
		StartCoroutine(ClaudePlanner.TestApiKey(key, workspace, (ok, result) => {
			testing = false;
			message = result;
			Refresh();
		}));
	}

	private void RemoveKey(){
		ClaudePlanner.SaveApiKey("");
		ClaudePlanner.SaveWorkspaceId("");
		message = "Saved key and workspace ID removed.";
		Refresh();
	}

	private void OpenReports(){
		string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "LLMAgentLogs"));
		Directory.CreateDirectory(dir);
		Application.OpenURL("file://" + dir);
	}

	/// <summary>Pasted keys often pick up spaces, line breaks or quotes; none are valid in a key.</summary>
	private static string CleanKey(string s){
		return new string(s.Where(c => char.IsWhiteSpace(c) == false && c != '"' && c != '\'').ToArray());
	}

	private static string KeyStatus(){
		string workspace = ClaudePlanner.GetWorkspaceId();
		string workspaceText = workspace.Length > 0 ? ", workspace " + workspace : "";
		if(ClaudePlanner.HasSavedKey()){
			string key = ClaudePlanner.GetApiKey();
			return "saved (ends in " + key.Substring(Mathf.Max(0, key.Length - 4)) + ")" + workspaceText;
		}
		if(string.IsNullOrEmpty(ClaudePlanner.GetApiKey()) == false){
			return "from the ANTHROPIC_API_KEY variable or key file" + workspaceText;
		}
		return "not set";
	}

	// ---- Building blocks (same approach as the simulator's LanguageToolsWindow) ----

	/// <summary>Buttons side by side across the right column, between yMin and yMax.</summary>
	private Button[] Row(string[] labels, float yMin, float yMax, System.Action<int> onSelect){
		const float left = .52f, right = .96f, gap = .01f;
		float width = (right - left - gap * (labels.Length - 1)) / labels.Length;
		Button[] buttons = new Button[labels.Length];
		for(int i = 0; i < labels.Length; i++){
			int index = i;
			float x = left + i * (width + gap);
			buttons[i] = MakeButton(labels[i], new Vector2(x, yMin), new Vector2(x + width, yMax), () => { onSelect(index); Refresh(); });
		}
		return buttons;
	}

	private Button MakeButton(string text, Vector2 min, Vector2 max, UnityAction action){
		Button button = Instantiate(template, transform, false);
		button.gameObject.name = text;
		UIObjectScalerType2 scaler = button.GetComponent<UIObjectScalerType2>();
		if(scaler != null){
			Destroy(scaler);
		}
		button.onClick = new Button.ButtonClickedEvent();
		button.onClick.AddListener(action);
		button.interactable = true;
		Stretch((RectTransform)button.transform, min, max);
		TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
		label.text = text;
		label.enableAutoSizing = true;
		label.fontSizeMin = 12;
		label.fontSizeMax = 24;
		return button;
	}

	private TMP_Text Label(string text, Vector2 min, Vector2 max, float size){
		GameObject obj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
		obj.transform.SetParent(transform, false);
		Stretch((RectTransform)obj.transform, min, max);
		TMP_Text label = obj.GetComponent<TMP_Text>();
		label.font = font;
		label.text = text;
		label.enableAutoSizing = true;
		label.fontSizeMin = 12;
		label.fontSizeMax = size;
		label.color = Color.white;
		label.raycastTarget = false;
		return label;
	}

	/// <summary>A single-line field. The text scrolls inside it, so a long pasted key can't change the layout.</summary>
	private TMP_InputField TextField(string placeholderText, bool password, Vector2 min, Vector2 max){
		// Built inactive so TMP_InputField's OnEnable sees its text components and creates the caret.
		GameObject go = new GameObject(password ? "API Key Field" : "Workspace Field", typeof(RectTransform), typeof(Image));
		go.SetActive(false);
		go.transform.SetParent(transform, false);
		Stretch((RectTransform)go.transform, min, max);
		Image background = go.GetComponent<Image>();
		Image buttonImage = template.GetComponent<Image>();
		background.sprite = buttonImage.sprite;
		background.type = buttonImage.type;
		background.color = Color.white;

		RectTransform area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
		area.SetParent(go.transform, false);
		area.anchorMin = Vector2.zero;
		area.anchorMax = Vector2.one;
		area.offsetMin = new Vector2(10, 2);
		area.offsetMax = new Vector2(-10, -2);

		TextMeshProUGUI placeholder = FieldText(area, "Placeholder");
		placeholder.text = placeholderText;
		placeholder.fontStyle = FontStyles.Italic;
		placeholder.color = new Color(0.5f, 0.5f, 0.5f, 1);
		TextMeshProUGUI text = FieldText(area, "Text");
		text.color = new Color(0.196f, 0.196f, 0.196f, 1);

		TMP_InputField field = go.AddComponent<TMP_InputField>();
		field.textViewport = area;
		field.textComponent = text;
		field.placeholder = placeholder;
		field.fontAsset = font;
		field.pointSize = 20;
		field.targetGraphic = background;
		field.lineType = TMP_InputField.LineType.SingleLine;
		field.contentType = password ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
		field.characterLimit = 0;
		field.onFocusSelectAll = true;
		go.SetActive(true);
		return field;
	}

	private TextMeshProUGUI FieldText(RectTransform area, string name){
		TextMeshProUGUI t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
		t.rectTransform.SetParent(area, false);
		t.rectTransform.anchorMin = Vector2.zero;
		t.rectTransform.anchorMax = Vector2.one;
		t.rectTransform.offsetMin = Vector2.zero;
		t.rectTransform.offsetMax = Vector2.zero;
		t.font = font;
		t.fontSize = 20;
		t.enableWordWrapping = false;
		t.overflowMode = TextOverflowModes.Overflow;
		t.alignment = TextAlignmentOptions.MidlineLeft;
		t.extraPadding = true;
		return t;
	}

	private static void Stretch(RectTransform rect, Vector2 min, Vector2 max){
		rect.anchorMin = min;
		rect.anchorMax = max;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;
	}
}
