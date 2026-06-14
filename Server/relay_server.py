import asyncio
import json
import random
import logging
import time

logging.basicConfig(level=logging.INFO)

from websockets.asyncio.server import serve
from websockets.exceptions import ConnectionClosed

PORT = 3001
rooms = {}  # roomCode -> { 'players': [ws1, ws2], 'state': 'waiting'|'playing', 'isPublic': bool, 'createdAt': str }

def generate_room_code():
    chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'
    return ''.join(random.choices(chars, k=6))

async def send_json(ws, mtype, data):
    try:
        await ws.send(json.dumps({
            'type': mtype,
            'data': json.dumps(data)
        }))
    except Exception:
        pass

async def relay(room, sender_ws, mtype, raw_data):
    for p in room['players']:
        if p != sender_ws:
            try:
                await p.send(raw_data)
            except Exception:
                pass

async def handler(ws):
    logging.info("Client connected")
    ws._room_code = None

    try:
        async for raw_msg in ws:
            try:
                msg = json.loads(raw_msg)
            except Exception:
                continue

            mtype = msg.get('type')
            raw_data_field = msg.get('data', '{}')
            data = {}
            if raw_data_field:
                try:
                    data = json.loads(raw_data_field) if isinstance(raw_data_field, str) else raw_data_field
                except Exception:
                    pass

            if mtype == 'create_room':
                is_public = data.get('isPublic', True)
                room_name = data.get('roomName', '')
                player_id = data.get('playerId', '')
                if is_public and room_name:
                    # Check if a public room with the same name already exists in the waiting list
                    name_exists = False
                    for r in rooms.values():
                        if r.get('isPublic', True) and r.get('state') == 'waiting' and r.get('roomName', '').strip().lower() == room_name.strip().lower():
                            name_exists = True
                            break
                    if name_exists:
                        await send_json(ws, 'error', { 'message': f"A public room named '{room_name}' already exists!" })
                        continue

                # Clean up any existing waiting/playing rooms hosted by the same player ID to prevent multiple rooms
                if player_id:
                    for rcode in list(rooms.keys()):
                        if rooms[rcode].get('playerId') == player_id:
                            rooms.pop(rcode, None)
                            logging.info(f"Closed old room {rcode} owned by player ID {player_id}")

                code = generate_room_code()
                while code in rooms:
                    code = generate_room_code()
                rooms[code] = {
                    'players': [ws],
                    'state': 'waiting',
                    'isPublic': is_public,
                    'roomName': room_name,
                    'playerId': player_id,
                    'createdAt': time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
                }
                ws._room_code = code
                await send_json(ws, 'room_created', { 'roomCode': code })
                logging.info(f"Room created: {code} (isPublic: {is_public})")

            elif mtype == 'join_room':
                code = data.get('roomCode', '').upper()
                room = rooms.get(code)
                if not room:
                    await send_json(ws, 'error', { 'message': 'Room not found' })
                    continue
                if len(room['players']) >= 2:
                    await send_json(ws, 'error', { 'message': 'Room is full' })
                    continue

                room['players'].append(ws)
                room['state'] = 'playing'
                ws._room_code = code

                # Notify both players
                await send_json(room['players'][0], 'game_start', { 'yourPlayer': 1 })
                await send_json(room['players'][1], 'game_start', { 'yourPlayer': 2 })
                logging.info(f"Room {code}: game started")

            elif mtype == 'list_rooms':
                open_rooms = []
                for code, room in rooms.items():
                    # Only return public rooms in 'waiting' state (i.e. only 1 player)
                    if room.get('isPublic', True) and room.get('state') == 'waiting' and len(room['players']) == 1:
                        open_rooms.append({
                            'roomCode': code,
                            'roomName': room.get('roomName', ''),
                            'latency': 15,  # Simulated latency
                            'createdAt': room.get('createdAt', time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())),
                            'isPublic': True
                        })
                await send_json(ws, 'room_list', { 'rooms': open_rooms })
                logging.info(f"Sent room list: {open_rooms}")

            elif mtype in ['unit_placed', 'unit_moved', 'unit_attacked', 'end_turn', 'unit_ability']:
                if ws._room_code and ws._room_code in rooms:
                    await relay(rooms[ws._room_code], ws, mtype, raw_msg)

    except ConnectionClosed:
        pass
    except Exception as e:
        logging.error(f"Error: {e}")
    finally:
        logging.info("Client disconnected")
        if ws._room_code and ws._room_code in rooms:
            room = rooms[ws._room_code]
            await relay(room, ws, 'opponent_disconnected', json.dumps({
                'type': 'opponent_disconnected',
                'data': '{}'
            }))
            rooms.pop(ws._room_code, None)
            logging.info(f"Room {ws._room_code} closed")

async def main():
    logging.info(f"Tactical Formation Relay Server running on ws://localhost:{PORT}")
    async with serve(handler, "0.0.0.0", PORT):
        await asyncio.Future()  # run forever

if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        logging.info("Relay server stopped.")
