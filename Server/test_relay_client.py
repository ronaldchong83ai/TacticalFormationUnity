import asyncio
import json
import websockets

async def test():
    uri = 'ws://localhost:3001'
    
    async with websockets.connect(uri) as ws1:
        create_msg = {
            'type': 'create_room',
            'data': json.dumps({
                'isPublic': True,
                'roomName': 'TestRoom123',
                'playerId': 'test-player-id'
            })
        }
        await ws1.send(json.dumps(create_msg))
        
        response = await ws1.recv()
        print('Host received:', response)
        
        async with websockets.connect(uri) as ws2:
            list_msg = {
                'type': 'list_rooms',
                'data': '{}'
            }
            await ws2.send(json.dumps(list_msg))
            
            list_response = await ws2.recv()
            print('Query client received:', list_response)
            
            data_dict = json.loads(list_response)
            if data_dict.get('type') != 'room_list':
                raise ValueError('Expected type room_list, got ' + str(data_dict.get('type')))
            
            inner_data = json.loads(data_dict['data'])
            if 'rooms' not in inner_data:
                raise ValueError('Expected "rooms" key in data')
            rooms = inner_data['rooms']
            if len(rooms) < 1:
                raise ValueError('Expected at least one room')
            
            room = rooms[0]
            print('Room details:', room)
            
            required_keys = ['roomCode', 'roomName', 'latency', 'createdAt', 'isPublic']
            for key in required_keys:
                if key not in room:
                    raise ValueError('Missing key: ' + key)
                
            print('SUCCESS: All verification checks passed!')

if __name__ == '__main__':
    asyncio.run(test())
