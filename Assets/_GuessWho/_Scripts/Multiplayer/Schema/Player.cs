// 
// THIS FILE HAS BEEN GENERATED AUTOMATICALLY
// DO NOT CHANGE IT MANUALLY UNLESS YOU KNOW WHAT YOU'RE DOING
// 
// GENERATED USING @colyseus/schema 5.0.53
// 

public partial class Player : global::Colyseus.Schema.Schema {
#if UNITY_5_3_OR_NEWER
	[global::UnityEngine.Scripting.Preserve]
#endif
	public Player() { }

	[global::Colyseus.Schema.Type(0, "string")]
	public string username = "";

	[global::Colyseus.Schema.Type(1, "int8")]
	public sbyte secretCardId = -1;

	[global::Colyseus.Schema.Type(2, "uint8")]
	public byte cardsActive = 24;

	[global::Colyseus.Schema.Type(3, "boolean")]
	public bool isReady = false;

	[global::Colyseus.Schema.Type(4, "boolean")]
	public bool wantsRematch = false;

	[global::Colyseus.Schema.Type(5, "boolean")]
	public bool connected = true;
}

