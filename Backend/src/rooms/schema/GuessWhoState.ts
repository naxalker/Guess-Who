import { Schema, MapSchema, type, view } from "@colyseus/schema";

export enum GamePhase {
    Waiting = "waiting",
    Preparing = "preparing",
    Countdown = "countdown",
    Playing = "playing",
    Finished = "finished",
}

export enum MessageType {
    Question = "question",
    Answer = "answer"
}

export enum AnswerMessage {
    Yes = "yes",
    No = "no",
    HardToSay = "hard_to_say",
}

export enum TurnStage {
    Asking = "asking",
    Answering = "answering",
    Resolving = "resolving",
}

export enum FinishReason {
    CorrectGuess = "correct_guess",
    WrongGuess = "wrong_guess",
    OpponentLeft = "opponent_left",
}

export class Player extends Schema {
    @type("string") username: string = "";
    // Visible only to the owner while playing; revealed to everyone when the game finishes.
    @view() @type("int8") secretCardId: number = -1;
    @type("uint8") cardsActive: number = 24;
    @type("boolean") isReady: boolean = false;
    @type("boolean") wantsRematch: boolean = false;
    // False while the player's connection is dropped and the server waits for a reconnect.
    @type("boolean") connected: boolean = true;
}

export class GuessWhoState extends Schema {
    @type({ map: Player }) players = new MapSchema<Player>();
    @type("string") phase: string = GamePhase.Waiting;
    @type("string") currentTurn: string = "";
    @type("string") turnStage: string = "";
    @type("uint8") countdown: number = 0;
    @type("uint8") turnTimer: number = 0;
    @type("string") winner: string = "";
    @type("string") finishReason: string = "";
    @type("int8") guessedCardId: number = -1;
}
