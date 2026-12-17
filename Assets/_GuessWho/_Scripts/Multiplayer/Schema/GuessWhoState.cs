// 
// THIS FILE HAS BEEN GENERATED AUTOMATICALLY
// DO NOT CHANGE IT MANUALLY UNLESS YOU KNOW WHAT YOU'RE DOING
// 
// GENERATED USING @colyseus/schema 5.0.53
// 

public partial class GuessWhoState : global::Colyseus.Schema.Schema {
#if UNITY_5_3_OR_NEWER
	[global::UnityEngine.Scripting.Preserve]
#endif
	public GuessWhoState() { }

	[global::Colyseus.Schema.Type(0, "map", typeof(global::Colyseus.Schema.MapSchema<Player>))]
	public global::Colyseus.Schema.MapSchema<Player> players = new global::Colyseus.Schema.MapSchema<Player>();

	[global::Colyseus.Schema.Type(1, "string")]
	public string phase = default(string);

	[global::Colyseus.Schema.Type(2, "string")]
	public string currentTurn = "";

	[global::Colyseus.Schema.Type(3, "string")]
	public string turnStage = "";

	[global::Colyseus.Schema.Type(4, "uint8")]
	public byte countdown = 0;

	[global::Colyseus.Schema.Type(5, "uint8")]
	public byte turnTimer = 0;

	[global::Colyseus.Schema.Type(6, "string")]
	public string winner = "";

	[global::Colyseus.Schema.Type(7, "string")]
	public string finishReason = "";

	[global::Colyseus.Schema.Type(8, "int8")]
	public sbyte guessedCardId = -1;
}

