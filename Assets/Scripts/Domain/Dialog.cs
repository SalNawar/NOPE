using System;
using System.Collections.Generic;

/// <summary>Who speaks a line in the interview transcript.</summary>
public enum DialogSpeaker
{
    /// <summary>The player's desk.</summary>
    Desk,

    /// <summary>The traveller.</summary>
    Traveller
}

/// <summary>What choosing a dialog choice does beyond appending lines and moving on.</summary>
public enum DialogAction
{
    /// <summary>Nothing else.</summary>
    None,

    /// <summary>The traveller hands a document over (DialogChoice.DocumentIndex): onto the desk, or straight to its window where no desk is wired.</summary>
    HandOverDocument,

    /// <summary>A narrative dialog ends: it is recorded for the end of the shift (DialogChoice.DialogId, EffectName).</summary>
    CompleteDialog,

    /// <summary>The player looks at one of the traveller's garments (DialogChoice.GarmentIndex): it goes into the compare bar.</summary>
    InspectGarment,

    /// <summary>The traveller signs a blank Stranding Waiver from the desk's pad and the desk files it (the endings and strandings spec §7.3): a valid signed waiver on file, the shift clock spends its minutes.</summary>
    SignWaiver,

    /// <summary>The player looks at the traveller's face (the document design spec, D8): who they are goes into the compare bar, to hold a paper's photo against.</summary>
    InspectFace,

    /// <summary>The desk asked for a paper (DialogChoice.Request) the traveller does not carry: they say so, and the workbench logs the paper as missing (FindingKind.PaperMissing; the desk-first redesign, item 7).</summary>
    NotCarried
}

/// <summary>
/// The keys that unlock the traveller wheel's locked choices (the desk-first
/// redesign, Saleh 2026-10-05, item 7: "you must find an issue to unlock a
/// question; even asking for a document must be highlighted by flagging
/// missing on the app"): a paper flagged missing unlocks its request, a
/// logged finding about a detail unlocks the question about that detail.
/// The same keys for every traveller (rule 3). Pure.
/// </summary>
public static class InterviewUnlocks
{
    /// <summary>The key a paper flagged missing gives: "missing:" and the request's id (FormRequest.Id: the form number, or the request group's id).</summary>
    public static string Missing(string requestId) => "missing:" + requestId;

    /// <summary>The key a logged finding about <paramref name="category"/> gives: "about:" and the category's name.</summary>
    public static string About(ClueCategory category) => "about:" + category;
}

/// <summary>
/// What a choice is, for renderers: the wheel orders its ring by kind, shows
/// each kind's icon and puts Back in its centre. A sub-menu entry takes the
/// kind of what it opens ("Ask about home >" is a Question). Append only.
/// </summary>
public enum DialogChoiceKind
{
    /// <summary>A reply inside a narrative dialog (and any choice not given a kind).</summary>
    Normal,

    /// <summary>The way back to the hub (the wheel's centre).</summary>
    Back,

    /// <summary>Something the desk asks the traveller to do: hand a document over, or a spoken request.</summary>
    Request,

    /// <summary>A question about home, small talk, or the ask menu's entry.</summary>
    Question,

    /// <summary>A look at a garment, or the look menu's entry.</summary>
    Look,

    /// <summary>The entry that starts a narrative dialog.</summary>
    Dialog
}

/// <summary>The wheel's rules for kinds: one order for every menu, and each kind's icon file name. Pure, so both are tested headless.</summary>
public static class DialogChoiceKinds
{
    /// <summary>Where a kind sorts: Back 0, Request 1, Question 2, Look 3, Dialog 4, Normal 5.</summary>
    public static int Rank(DialogChoiceKind kind)
    {
        switch (kind)
        {
            case DialogChoiceKind.Back: return 0;
            case DialogChoiceKind.Request: return 1;
            case DialogChoiceKind.Question: return 2;
            case DialogChoiceKind.Look: return 3;
            case DialogChoiceKind.Dialog: return 4;
            default: return 5;
        }
    }

    /// <summary>
    /// The choices as the wheel shows them: grouped by <see cref="Rank"/>, in
    /// their given order within a kind (a stable sort), nulls dropped; a new
    /// list (empty for null).
    /// </summary>
    public static IReadOnlyList<DialogChoice> Arrange(IReadOnlyList<DialogChoice> choices)
    {
        var order = new List<int>();
        for (int i = 0; choices != null && i < choices.Count; i++)
            if (choices[i] != null)
                order.Add(i);

        // List.Sort is not stable: ties keep their given position.
        order.Sort((a, b) =>
        {
            int byKind = Rank(choices[a].Kind).CompareTo(Rank(choices[b].Kind));
            return byKind != 0 ? byKind : a.CompareTo(b);
        });

        var arranged = new List<DialogChoice>(order.Count);
        foreach (int i in order)
            arranged.Add(choices[i]);
        return arranged;
    }

    /// <summary>The kind's icon file name, "wheel_" + the kind in lower case ("wheel_request"); final art by that name replaces the placeholder.</summary>
    public static string IconName(DialogChoiceKind kind) => "wheel_" + kind.ToString().ToLowerInvariant();
}

/// <summary>Reading lines said (pure).</summary>
public static class DialogLines
{
    /// <summary>The last of <paramref name="lines"/> <paramref name="speaker"/> said (null lines skipped), or null: the line the BABEL rack replays (the traveller's last; the desk machines spec §10).</summary>
    public static DialogLine LastBy(IReadOnlyList<DialogLine> lines, DialogSpeaker speaker)
    {
        for (int i = (lines?.Count ?? 0) - 1; i >= 0; i--)
            if (lines[i] != null && lines[i].Speaker == speaker)
                return lines[i];
        return null;
    }
}

/// <summary>One transcript line. Immutable; an answer line also carries the fact it states, and a traveller's line the spans that stay English when it shows untranslated.</summary>
public sealed class DialogLine
{
    /// <summary>A spoken line, optionally with the expression a premade shows while saying it and its key-word spans (KeyWords.Spans; null for none).</summary>
    public DialogLine(string id, DialogSpeaker speaker, string text, string expression = null, IReadOnlyList<(int start, int length)> english = null,
                      IReadOnlyList<(int start, int length, string name)> slots = null)
        : this(id, speaker, text, false, default, null, false, expression, english, null, slots)
    {
    }

    private DialogLine(string id, DialogSpeaker speaker, string text, bool isAnswer, ClueCategory category, string value, bool isTell, string expression,
                       IReadOnlyList<(int start, int length)> english, string gesture, IReadOnlyList<(int start, int length, string name)> slots)
    {
        Slots = slots ?? Array.Empty<(int start, int length, string name)>();
        Gesture = gesture;
        Id = id;
        Speaker = speaker;
        Text = text;
        IsAnswer = isAnswer;
        Category = category;
        Value = value;
        IsTell = isTell;
        Expression = expression;
        English = english ?? Array.Empty<(int start, int length)>();
    }

    /// <summary>A traveller's answer line: its sentence and key-word spans (null for none), plus the answer's category, canonical value and tell flag (no expression).</summary>
    public static DialogLine Answer(string id, string text, InterviewAnswer a, IReadOnlyList<(int start, int length)> english = null,
                                    IReadOnlyList<(int start, int length, string name)> slots = null) =>
        new DialogLine(id, DialogSpeaker.Traveller, text, true, a != null ? a.category : default, a != null ? a.value : null, a != null && a.isTell, null, english, null, slots);

    /// <summary>This line with the pose category the traveller takes while saying it (TravellerPose: a challenge's reply or a reaction to a denial is "objecting").</summary>
    public DialogLine WithGesture(string gesture) =>
        new DialogLine(Id, Speaker, Text, IsAnswer, Category, Value, IsTell, Expression, English, gesture, Slots);

    /// <summary>Stable id (the transcript names its row Line_{Id}).</summary>
    public string Id { get; }

    /// <summary>Who says it.</summary>
    public DialogSpeaker Speaker { get; }

    /// <summary>The sentence.</summary>
    public string Text { get; }

    /// <summary>True for an answer to a question (the only compare-clickable rows).</summary>
    public bool IsAnswer { get; }

    /// <summary>The answered category (answers only).</summary>
    public ClueCategory Category { get; }

    /// <summary>The canonical value the sentence contains verbatim (answers only).</summary>
    public string Value { get; }

    /// <summary>True when the answer is a liar's Answer tell.</summary>
    public bool IsTell { get; }

    /// <summary>The expression a premade shows while saying the line (a LookKeys.Expressions token), or null.</summary>
    public string Expression { get; }

    /// <summary>The pose category the traveller takes while saying the line (a TravellerPose category), or null for its default (TravellerPose.ForLine: an answer explains, any other line is neutral).</summary>
    public string Gesture { get; }

    /// <summary>
    /// The spans of <see cref="Text"/> that stay English when the line shows
    /// untranslated (the key words: KeyWords.Spans, from the formatter),
    /// sorted and apart; empty for none (a desk line: always English). Never null.
    /// </summary>
    public IReadOnlyList<(int start, int length)> English { get; }

    /// <summary>
    /// The ranges of <see cref="Text"/> that hold a slot's fill which does not
    /// stay English (KeyWords.OpenSlots: an answer's value, a confrontation's
    /// value and other), each with its slot's name; empty for none. Real
    /// speech names each as one part of the line (RealSpeech). Never null.
    /// </summary>
    public IReadOnlyList<(int start, int length, string name)> Slots { get; }
}

/// <summary>One choice the player can pick at a node.</summary>
public sealed class DialogChoice
{
    /// <summary>A sub-menu entry offered only while the menu it opens (Next) offers a choice besides Back (the wheel's differences menu: shown once a logged difference can be asked about, gone once every one was).</summary>
    public bool HideWhenSpent;

    /// <summary>Id, unique within the graph.</summary>
    public string Id;

    /// <summary>The choice's label on the traveller wheel.</summary>
    public string Label;

    /// <summary>What the choice is, for renderers (Normal unless set).</summary>
    public DialogChoiceKind Kind;

    /// <summary>Lines appended to the transcript when chosen.</summary>
    public List<DialogLine> Lines = new List<DialogLine>();

    /// <summary>Node to move to; null or empty stays on the current node.</summary>
    public string Next;

    /// <summary>True when the choice leaves the menu once picked (per traveller).</summary>
    public bool OneShot;

    /// <summary>What else choosing it does.</summary>
    public DialogAction Action;

    /// <summary>HandOverDocument: index of the document in paper order.</summary>
    public int DocumentIndex = -1;

    /// <summary>InspectGarment: index of the garment in the traveller's look (TravellerLook.Garments).</summary>
    public int GarmentIndex = -1;

    /// <summary>CompleteDialog: the finished dialog's id.</summary>
    public string DialogId;

    /// <summary>CompleteDialog: the EffectSO asset name to apply at the end of the shift (empty = none).</summary>
    public string EffectName;

    /// <summary>
    /// The key that unlocks the choice (InterviewUnlocks): null offers it from
    /// the start; set, the choice is offered only once its runner was unlocked
    /// with the key (DialogRunner.Unlock; the desk-first redesign, item 7).
    /// </summary>
    public string Unlock;

    /// <summary>A document request's request (the paper it asks for, FormRequests.Build), or null for any other choice.</summary>
    public FormRequest Request;
}

/// <summary>One node of the runtime graph.</summary>
public sealed class DialogNode
{
    /// <summary>Id, unique within the graph.</summary>
    public string Id;

    /// <summary>Lines appended every time the node is entered.</summary>
    public List<DialogLine> Lines = new List<DialogLine>();

    /// <summary>The choices offered here.</summary>
    public List<DialogChoice> Choices = new List<DialogChoice>();
}

/// <summary>A traveller's interview as a graph of nodes, built per traveller (InterviewScript.Build).</summary>
public sealed class DialogGraph
{
    /// <summary>Nodes by id.</summary>
    private readonly Dictionary<string, DialogNode> _nodes = new Dictionary<string, DialogNode>();

    /// <summary>Creates a graph that starts at <paramref name="startNodeId"/>.</summary>
    public DialogGraph(string startNodeId)
    {
        StartNodeId = startNodeId;
    }

    /// <summary>Where a runner starts.</summary>
    public string StartNodeId { get; }

    /// <summary>Adds a node.</summary>
    /// <exception cref="ArgumentException">A node with the same id exists.</exception>
    public void Add(DialogNode node)
    {
        if (node == null || node.Id == null)
            throw new ArgumentException("A dialog node needs an id.");
        if (_nodes.ContainsKey(node.Id))
            throw new ArgumentException($"Dialog node '{node.Id}' is added twice.");
        _nodes.Add(node.Id, node);
    }

    /// <summary>The node with this id, or null.</summary>
    public DialogNode Node(string id) =>
        id != null && _nodes.TryGetValue(id, out DialogNode node) ? node : null;
}

/// <summary>
/// Plays a dialog graph: an append-only transcript and the choices of the
/// current node. Pure, so every step is tested headless.
/// </summary>
public sealed class DialogRunner
{
    private readonly DialogGraph _graph;
    private readonly List<DialogLine> _transcript = new List<DialogLine>();
    private readonly HashSet<string> _used = new HashSet<string>();
    private readonly HashSet<string> _unlocked = new HashSet<string>();
    private DialogNode _current;

    /// <summary>Starts with the opening lines, then enters the start node (appending its lines).</summary>
    public DialogRunner(DialogGraph graph, IEnumerable<DialogLine> opening)
    {
        _graph = graph;
        if (opening != null)
            foreach (DialogLine line in opening)
                if (line != null)
                    _transcript.Add(line);

        Enter(graph != null ? graph.Node(graph.StartNodeId) : null);
    }

    /// <summary>Every line so far, in order (append-only; a live view).</summary>
    public IReadOnlyList<DialogLine> Transcript => _transcript;

    /// <summary>Appends <paramref name="lines"/> to the transcript (the reaction to the stamp, said after the interview; null lines skipped).</summary>
    public void Append(IEnumerable<DialogLine> lines)
    {
        if (lines == null)
            return;
        foreach (DialogLine line in lines)
            if (line != null)
                _transcript.Add(line);
    }

    /// <summary>The current node's choices minus the locked ones (DialogChoice.Unlock not yet given), the used one-shot ones and any spent sub-menu entry (DialogChoice.HideWhenSpent), as a fresh list.</summary>
    public IReadOnlyList<DialogChoice> Choices
    {
        get
        {
            var choices = new List<DialogChoice>();
            if (_current != null)
                foreach (DialogChoice c in _current.Choices)
                    if (c != null && Open(c) && !(c.HideWhenSpent && !Offers(c.Next)))
                        choices.Add(c);
            return choices;
        }
    }

    /// <summary>
    /// Unlocks every choice whose DialogChoice.Unlock is <paramref name="key"/>
    /// (InterviewUnlocks; kept for the rest of the interview). True when the
    /// key is new; false for a blank key or one given already.
    /// </summary>
    public bool Unlock(string key) => !string.IsNullOrEmpty(key) && _unlocked.Add(key);

    /// <summary>True once <paramref name="key"/> was given (Unlock).</summary>
    public bool IsUnlocked(string key) => key != null && _unlocked.Contains(key);

    /// <summary>True when a choice can be offered: unlocked (or never locked) and not a used one-shot.</summary>
    private bool Open(DialogChoice c) => (c.Unlock == null || _unlocked.Contains(c.Unlock)) && !(c.OneShot && _used.Contains(c.Id));

    /// <summary>True when node <paramref name="nodeId"/> offers a choice besides Back (unlocked, its one-shot choices not yet used).</summary>
    private bool Offers(string nodeId)
    {
        DialogNode node = _graph != null ? _graph.Node(nodeId) : null;
        if (node == null)
            return false;
        foreach (DialogChoice c in node.Choices)
            if (c != null && c.Kind != DialogChoiceKind.Back && Open(c))
                return true;
        return false;
    }

    /// <summary>
    /// Picks a currently offered choice: appends its lines, marks it used if
    /// one-shot, and moves to its Next node (a null, empty or unknown Next
    /// stays). Returns the choice, or null (changing nothing) when the id is
    /// not among <see cref="Choices"/>.
    /// </summary>
    public DialogChoice Choose(string choiceId)
    {
        DialogChoice choice = null;
        foreach (DialogChoice c in Choices)
        {
            if (c.Id == choiceId)
            {
                choice = c;
                break;
            }
        }

        if (choice == null)
            return null;

        foreach (DialogLine line in choice.Lines)
            if (line != null)
                _transcript.Add(line);

        if (choice.OneShot)
            _used.Add(choice.Id);

        DialogNode next = string.IsNullOrEmpty(choice.Next) ? null : _graph.Node(choice.Next);
        if (next != null)
            Enter(next);

        return choice;
    }

    /// <summary>
    /// The choices node <paramref name="nodeId"/> offers now (unlocked, its
    /// one-shot choices not yet used), Back left out, in its order, as a
    /// fresh list: the Interview Protocols' card ring reads the ask menu so
    /// (ProtocolDeck). Empty for an unknown node.
    /// </summary>
    public IReadOnlyList<DialogChoice> Offered(string nodeId)
    {
        var offered = new List<DialogChoice>();
        DialogNode node = _graph != null ? _graph.Node(nodeId) : null;
        if (node != null)
            foreach (DialogChoice c in node.Choices)
                if (c != null && c.Kind != DialogChoiceKind.Back && Open(c))
                    offered.Add(c);
        return offered;
    }

    /// <summary>
    /// Picks choice <paramref name="choiceId"/> of node <paramref name="nodeId"/>
    /// wherever the dialog stands (the Interview Protocols' card ring asks a
    /// question with the wheel shut, demo 1018a note 14): its lines are
    /// appended and a one-shot choice is marked used, as Choose does, but the
    /// current node stays (its Next is not entered). Returns the choice, or
    /// null (changing nothing) when that node does not offer it now.
    /// </summary>
    public DialogChoice ChooseFrom(string nodeId, string choiceId)
    {
        DialogChoice choice = null;
        foreach (DialogChoice c in Offered(nodeId))
            if (c.Id == choiceId)
            {
                choice = c;
                break;
            }
        if (choice == null)
            return null;
        foreach (DialogLine line in choice.Lines)
            if (line != null)
                _transcript.Add(line);
        if (choice.OneShot)
            _used.Add(choice.Id);
        return choice;
    }

    /// <summary>Makes a node current and appends its lines.</summary>
    private void Enter(DialogNode node)
    {
        if (node == null)
            return;

        _current = node;
        foreach (DialogLine line in node.Lines)
            if (line != null)
                _transcript.Add(line);
    }
}
