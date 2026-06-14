const WebSocket = require('ws');

const PORT = process.env.PORT || 3001;
const wss = new WebSocket.Server({ port: PORT });

const rooms = new Map(); // roomCode -> { players: [ws1, ws2], state: 'waiting'|'playing' }

function generateRoomCode() {
    const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
    let code = '';
    for (let i = 0; i < 6; i++) code += chars[Math.floor(Math.random() * chars.length)];
    return code;
}

function send(ws, type, data) {
    if (ws.readyState === WebSocket.OPEN) {
        ws.send(JSON.stringify({ type, data: JSON.stringify(data) }));
    }
}

function relay(room, senderWs, type, data) {
    room.players.forEach(p => {
        if (p !== senderWs && p.readyState === WebSocket.OPEN) {
            p.send(JSON.stringify({ type, data: typeof data === 'string' ? data : JSON.stringify(data) }));
        }
    });
}

wss.on('connection', (ws) => {
    console.log('Client connected');
    ws._roomCode = null;

    ws.on('message', (raw) => {
        console.log('Received message:', raw.toString());
        let msg;
        try { msg = JSON.parse(raw); } catch { return; }
        // Unity → relay message type aliases
        const typeMap = {
            'create_room': 'create_room',
            'join_room': 'join_room',
            'send_message': 'game_message',
            'search_rooms': 'search_rooms',
            'refresh_rooms': 'list_rooms',
            'list_rooms': 'list_rooms',
        };
        const rawType = msg.type;
        const type = typeMap[rawType] || rawType;
        const data = msg.data ? (typeof msg.data === 'string' ? JSON.parse(msg.data) : msg.data) : {};

        switch (type) {
            case 'create_room': {
                const playerId = data.playerId;

                // Clean up any existing room hosted by the same playerId
                if (playerId) {
                    for (const [code, room] of rooms.entries()) {
                        if (room.playerId === playerId) {
                            console.log(`Cleaning up old room ${code} hosted by player ${playerId}`);
                            relay(room, null, 'opponent_disconnected', {});
                            room.players.forEach(p => {
                                p._roomCode = null;
                            });
                            rooms.delete(code);
                        }
                    }
                }

                // Clean up any existing room associated with this socket
                if (ws._roomCode && rooms.has(ws._roomCode)) {
                    console.log(`Cleaning up old room ${ws._roomCode} associated with this socket`);
                    const oldRoom = rooms.get(ws._roomCode);
                    relay(oldRoom, ws, 'opponent_disconnected', {});
                    oldRoom.players.forEach(p => {
                        p._roomCode = null;
                    });
                    rooms.delete(ws._roomCode);
                }

                let code = generateRoomCode();
                while (rooms.has(code)) code = generateRoomCode();
                const isPublic = data.isPublic !== false && data.private !== true;
                const roomName = data.roomName || data.name || '';
                rooms.set(code, { 
                    players: [ws], 
                    state: 'waiting', 
                    isPublic, 
                    roomName, 
                    created: Date.now(),
                    playerId: playerId
                });
                ws._roomCode = code;
                send(ws, 'room_created', { roomCode: code });
                console.log(`Room created: ${code} (name: ${roomName}) for player ${playerId}`);
                break;
            }

            case 'join_room': {
                const code = (data.roomCode || '').toUpperCase();
                const room = rooms.get(code);
                if (!room) {
                    send(ws, 'error', { message: 'Room not found' });
                    return;
                }
                if (room.players.length >= 2) {
                    send(ws, 'error', { message: 'Room is full' });
                    return;
                }
                room.players.push(ws);
                room.state = 'playing';
                ws._roomCode = code;

                // Notify both players
                send(room.players[0], 'game_start', { yourPlayer: 1 });
                send(room.players[1], 'game_start', { yourPlayer: 2 });
                console.log(`Room ${code}: game started`);
                break;
            }

            case 'list_rooms':
            case 'search_rooms':
            case 'refresh_rooms': {
                const open_rooms = [];
                for (const [code, room] of rooms.entries()) {
                    if (room.players.length === 1 && room.isPublic) {
                        open_rooms.push({
                            roomCode: code,
                            roomName: room.roomName,
                            latency: room.latency || 15,
                            createdAt: new Date(room.created || Date.now()).toISOString(),
                            isPublic: true
                        });
                    }
                }
                send(ws, 'room_list', { rooms: open_rooms });
                break;
            }

            case 'unit_placed':
            case 'unit_moved':
            case 'unit_attacked':
            case 'end_turn':
            case 'unit_ability': {
                if (ws._roomCode && rooms.has(ws._roomCode)) {
                    relay(rooms.get(ws._roomCode), ws, type, msg.data);
                }
                break;
            }
        }
    });

    ws.on('close', () => {
        console.log('Client disconnected');
        if (ws._roomCode && rooms.has(ws._roomCode)) {
            const room = rooms.get(ws._roomCode);
            relay(room, ws, 'opponent_disconnected', {});
            rooms.delete(ws._roomCode);
            console.log(`Room ${ws._roomCode} closed`);
        }
    });
});

// Cleanup stale rooms every 5 minutes
setInterval(() => {
    for (const [code, room] of rooms) {
        const allDead = room.players.every(p => p.readyState !== WebSocket.OPEN);
        if (allDead) {
            rooms.delete(code);
            console.log(`Stale room ${code} cleaned up`);
        }
    }
}, 300000);

console.log(`Tactical Formation Relay Server running on ws://localhost:${PORT}`);
