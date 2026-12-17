import { Room, Client, validate, Delayed } from "colyseus";
import { z } from "zod";
import { StateView } from "@colyseus/schema";
import { GamePhase, GuessWhoState, Player, AnswerMessage, TurnStage, MessageType, FinishReason } from "./schema/GuessWhoState.js";

const CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

export class GuessWhoRoom extends Room {
    LOBBY_CHANNEL = "guess_who_lobby";
    maxClients = 2;
    timer?: Delayed;
    turnTimer?: Delayed;
    state = new GuessWhoState();

    messages = {
        "update_active_cards": validate(z.object({
            count: z.number().min(0).max(24)
        }), (client, payload) => {
            const player = this.state.players.get(client.sessionId);
            if (player) {
                player.cardsActive = payload.count;
            }
        }),

        "select_character": validate(z.object({
            cardId: z.number().int().min(0).max(23)
        }), (client, payload) => {
            const player = this.state.players.get(client.sessionId);
            if (player && this.state.phase === GamePhase.Preparing) {
                player.secretCardId = payload.cardId;
            }
        }),

        "toggle_ready": (client: Client) => {
            const player = this.state.players.get(client.sessionId);
            if (player &&
                this.state.phase === GamePhase.Preparing &&
                player.secretCardId !== -1
            ) {
                player.isReady = !player.isReady;
                this.checkBothReady();
            }
        },

        "send_question": validate(z.object({
            text: z.string().min(1).max(256)
        }), (client, payload) => {
            if (this.state.phase === GamePhase.Playing && this.state.currentTurn === client.sessionId && this.state.turnStage === TurnStage.Asking) {
                this.broadcast("chat_message", {
                    senderId: client.sessionId,
                    type: MessageType.Question,
                    text: payload.text
                });

                this.enterStage(TurnStage.Answering);
            }
        }),

        "send_answer": validate(z.object({
            answer: z.enum(AnswerMessage),
        }), (client, payload) => {
            if (this.state.phase === GamePhase.Playing && this.state.currentTurn !== client.sessionId && this.state.turnStage === TurnStage.Answering) {
                this.broadcast("chat_message", {
                    senderId: client.sessionId,
                    type: MessageType.Answer,
                    text: payload.answer
                });

                if (payload.answer === AnswerMessage.HardToSay)
                    this.enterStage(TurnStage.Asking);
                else
                    this.enterStage(TurnStage.Resolving);
            }
        }),

        "end_turn": (client: Client) => {
            if (this.state.phase === GamePhase.Playing && this.state.currentTurn === client.sessionId) {
                this.endTurn();
            }
        },

        // A guess is allowed on your own turn, except while waiting for the opponent's answer.
        // Right guess wins, wrong guess loses.
        "make_guess": validate(z.object({
            cardId: z.number().int().min(0).max(23)
        }), (client, payload) => {
            if (this.state.phase !== GamePhase.Playing ||
                this.state.currentTurn !== client.sessionId ||
                this.state.turnStage === TurnStage.Answering) {
                return;
            }

            const opponentId = this.getOpponentId(client.sessionId);
            const opponent = opponentId && this.state.players.get(opponentId);
            if (!opponent) return;

            const correct = opponent.secretCardId === payload.cardId;
            this.state.guessedCardId = payload.cardId;
            this.finishGame(
                correct ? client.sessionId : opponentId,
                correct ? FinishReason.CorrectGuess : FinishReason.WrongGuess
            );
        }),

        "toggle_rematch": (client: Client) => {
            const player = this.state.players.get(client.sessionId);
            if (!player || this.state.phase !== GamePhase.Finished || this.state.players.size !== 2) return;

            player.wantsRematch = !player.wantsRematch;

            let allWant = true;
            this.state.players.forEach(p => { if (!p.wantsRematch) allWant = false; });
            if (allWant) this.startRematch();
        }
    };

    generateRoomIdSingle(): string {
        let result = "";
        for (let i = 0; i < 6; i++) {
            result += CHARS.charAt(Math.floor(Math.random() * CHARS.length));
        }
        return result;
    }

    async generateRoomId(): Promise<string> {
        const currentIds = await this.presence.smembers(this.LOBBY_CHANNEL);
        let id: string;
        do {
            id = this.generateRoomIdSingle();
        } while (currentIds.includes(id));

        await this.presence.sadd(this.LOBBY_CHANNEL, id);
        return id;
    }

    async onCreate(options: any) {
        this.roomId = await this.generateRoomId();
    }

    async onDispose() {
        this.presence.srem(this.LOBBY_CHANNEL, this.roomId);
    }

    onJoin(client: Client, options: any) {
        const newPlayer = new Player();
        newPlayer.username = options.username || "Anonymous";
        this.state.players.set(client.sessionId, newPlayer);

        // Each client sees only its own secret card until the game is over.
        client.view = new StateView();
        client.view.add(newPlayer);

        if (this.state.players.size === 2) {
            this.state.phase = GamePhase.Preparing;
        }
    }

    onLeave(client: Client, code?: number) {
        this.state.players.delete(client.sessionId);

        if (this.state.phase === GamePhase.Playing) {
            const remainingId = Array.from(this.state.players.keys())[0];
            if (remainingId) {
                this.finishGame(remainingId, FinishReason.OpponentLeft);
                return;
            }
        }

        if (this.state.phase === GamePhase.Finished) return;

        this.clearTimers();
        this.state.players.forEach(p => { p.isReady = false; });
        this.state.phase = GamePhase.Waiting;
    }

    private checkBothReady() {
        let allReady = true;
        this.state.players.forEach(p => { if (!p.isReady) allReady = false; });

        if (allReady && this.state.players.size === 2) {
            this.startCountdown();
        }
    }

    private startCountdown() {
        this.state.phase = GamePhase.Countdown;
        this.state.countdown = 4;

        this.timer = this.clock.setInterval(() => {
            this.state.countdown--;

            if (this.state.countdown <= 0) {
                this.timer?.clear();
                this.startGame();
            }
        }, 1000);
    }

    private startGame() {
        this.state.phase = GamePhase.Playing;
        this.state.currentTurn = Array.from(this.state.players.keys())[0];
        this.enterStage(TurnStage.Asking);
    }

    private enterStage(stage: TurnStage) {
        this.turnTimer?.clear();

        this.state.turnStage = stage;
        this.state.turnTimer = 60;

        this.turnTimer = this.clock.setInterval(() => {
            this.state.turnTimer--;
            if (this.state.turnTimer <= 0) {
                this.processStageTimeout(stage);
            }
        }, 1000);
    }

    private processStageTimeout(stage: TurnStage) {
        if (stage === TurnStage.Answering) {
            this.enterStage(TurnStage.Asking);
        } else {
            this.endTurn();
        }
    }

    private endTurn() {
        const ids = Array.from(this.state.players.keys());
        this.state.currentTurn = ids.find(id => id !== this.state.currentTurn) || ids[0];
        this.enterStage(TurnStage.Asking);
    }

    private getOpponentId(sessionId: string): string | undefined {
        return Array.from(this.state.players.keys()).find(id => id !== sessionId);
    }

    private clearTimers() {
        this.timer?.clear();
        this.turnTimer?.clear();
        this.timer = undefined;
        this.turnTimer = undefined;
    }

    private finishGame(winnerId: string, reason: FinishReason) {
        this.clearTimers();

        this.state.winner = winnerId;
        this.state.finishReason = reason;
        this.state.turnStage = "";
        this.state.turnTimer = 0;
        this.state.phase = GamePhase.Finished;

        // Reveal every secret card to everyone.
        this.clients.forEach(c => {
            this.state.players.forEach(p => {
                if (!c.view.has(p)) c.view.add(p);
            });
        });
    }

    private startRematch() {
        this.state.players.forEach(p => {
            p.secretCardId = -1;
            p.isReady = false;
            p.cardsActive = 24;
            p.wantsRematch = false;
        });

        // Hide the opponent's secret again.
        this.clients.forEach(c => {
            this.state.players.forEach((p, sessionId) => {
                if (sessionId !== c.sessionId && c.view.has(p)) c.view.remove(p);
            });
        });

        this.state.winner = "";
        this.state.finishReason = "";
        this.state.guessedCardId = -1;
        this.state.currentTurn = "";
        this.state.turnStage = "";
        this.state.phase = GamePhase.Preparing;
    }
}