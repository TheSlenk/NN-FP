import socket, json
import numpy as np
import torch
import torch.nn as nn
import torch.optim as optim
from collections import deque
import random
import os
from multiprocessing import Process
 
class QNetwork(nn.Module):
    def __init__(self, input_size: int, output_size: int):
        super().__init__()

        self.fc = nn.Sequential(
            nn.Linear(input_size, 128),
            nn.SiLU(),
            nn.Linear(128, 64),
            nn.SiLU(),
            nn.Linear(64, output_size)
        )
    
    def forward(self, x):
        return self.fc(x)

class DQNAgent:
    def __init__(self):
        self.state_size = 11
        self.action_size = 32

        self.device = torch.device('cuda' if torch.cuda.is_available() else 'cpu')
        print(f'Using device: {self.device}')

        self.q_network = QNetwork(self.state_size, self.action_size).to(self.device)
        self.target_network = QNetwork(self.state_size, self.action_size).to(self.device)
        self.target_network.load_state_dict(self.q_network.state_dict())

        self.optimizer = optim.Adam(self.q_network.parameters(), lr=0.005)
        self.criterion = nn.MSELoss()

        self.gamma = 0.95
        self.epsilon = 1.0
        self.epsilon_min = 0.05
        self.epsilon_decay = 0.995
        self.target_update = 5

        self.memory = deque(maxlen=15_000)
        self.batch_size = 64

        self.episode_count = 0
        self.train_step = 0

        self.actions = self._generate_actions()

    def _generate_actions(self):
        actions = []
        for i in range(self.action_size):
            binary = format(i, '05b')
            action = [int(b) for b in binary]
            actions.append(action)
        return actions

    def _state_to_vector(self, state_dict: dict):
        def _parse_vector(vector: dict) -> list[float]:
            return [float(vector['x']), float(vector['y'])]
        
        pos = _parse_vector(state_dict['Position'])
        rot = [float(state_dict['Rotation'])]
        vel = _parse_vector(state_dict['Velocity'])
        ball_pos = _parse_vector(state_dict['BallPosition'])
        ball_vel = _parse_vector(state_dict['BallVelocity'])
        opp_pos = _parse_vector(state_dict['OpponentPosition'])

        return np.array(pos + rot + vel + ball_pos + ball_vel + opp_pos)
    
    def _action_to_index(self, action_dict: dict):
        move, rotate, jump = action_dict['Move'], action_dict['Rotate'], action_dict['Jump']
        def _parse_value(value: int) -> list[int]:
            match value:
                case -1:
                    return [1, 0]
                case 0:
                    return [0, 0]
                case 1:
                    return [0, 1]
        
        action_vec = _parse_value(move) + _parse_value(rotate) + [jump]
        return self.actions.index(action_vec)

    def _state_to_tensor(self, state_dict: dict):
        vector = self._state_to_vector(state_dict)
        return torch.FloatTensor(vector).to(self.device)
    
    def get_action(self, state_dict: dict):
        rdm = np.random.rand()
        if rdm <= self.epsilon:
            action_idx = random.randrange(self.action_size)
        else:
            state_tensor = self._state_to_tensor(state_dict)
            with torch.no_grad():
                q_values = self.q_network(state_tensor)
            action_idx = q_values.argmax().item()
        
        return self.actions[action_idx], action_idx

    def remember(self, state, action_idx, reward, next_state, done):
        self.memory.append((state, action_idx, reward, next_state, done))

    def train(self):
        if len(self.memory) < self.batch_size:
            return 0.0

        batch = random.sample(self.memory, self.batch_size)

        states = []
        actions = []
        rewards = []
        next_states = []
        dones = []

        for state, action_idx, reward, next_state, done in batch:
            states.append(self._state_to_vector(state))
            next_states.append(self._state_to_vector(next_state))
            actions.append(self._action_to_index(action_idx))
            rewards.append(reward)
            dones.append(done)
        
        states = torch.FloatTensor(np.array(states)).to(self.device)
        actions = torch.LongTensor(actions).to(self.device)
        rewards = torch.FloatTensor(rewards).to(self.device)
        next_states = torch.FloatTensor(np.array(next_states)).to(self.device)
        dones = torch.FloatTensor(dones).to(self.device)

        current_q_values = self.q_network(states).gather(1, actions.unsqueeze(1))

        with torch.no_grad():
            next_q_values = self.target_network(next_states).max(1)[0]
            target_q_values = rewards + (1 - dones) * self.gamma * next_q_values
        
        loss = self.criterion(current_q_values.squeeze(), target_q_values)

        self.optimizer.zero_grad()
        loss.backward()
        nn.utils.clip_grad_norm_(self.q_network.parameters(), 1.0)
        self.optimizer.step()

        self.train_step += 1

        return loss.item()
    
    def update_target_network(self):
        self.target_network.load_state_dict(self.q_network.state_dict())
    
    def decay_epsilon(self):
        if self.epsilon > self.epsilon_min:
            self.epsilon *= self.epsilon_decay
    
    def save(self, filename='red_dqn_model.pth'):
        torch.save({
            'q_network_state_dict': self.q_network.state_dict(),
            'target_network_state_dict': self.target_network.state_dict(),
            'optimizer_state_dict': self.optimizer.state_dict(),
            'epsilon': self.epsilon,
            'episode_count': self.episode_count,
            'train_step': self.train_step
        }, filename)
        print(f'Model saved to {filename}')

    def load(self, filename='red_dqn_model.pth'):
        if os.path.exists(filename):
            checkpoint = torch.load(filename, map_location=self.device)
            self.q_network.load_state_dict(checkpoint['q_network_state_dict'])
            self.target_network.load_state_dict(checkpoint['target_network_state_dict'])
            self.optimizer.load_state_dict(checkpoint['optimizer_state_dict'])
            self.epsilon = checkpoint['epsilon']
            self.episode_count = checkpoint['episode_count']
            self.train_step = checkpoint['train_step']
            print(f'Imported saved model from {filename}')
        else:
            print('No saved model found, starting fresh')
        
def _parse_action(action_vec):
    def combine_tuple(t: tuple):
        first, second = t

        if first == 1 and second == 1:
            return 0
        if first == 1:
            return -1
        if second == 1:
            return 1
        else:
            return 0
    
    move = combine_tuple((action_vec[0], action_vec[1]))
    rot = combine_tuple((action_vec[2], action_vec[3]))
    jump = action_vec[4]

    res = {'Move': move, 'Rotate': rot, 'Jump': jump}
    return res


def run_server(host: str, port: int):
    
    host = '127.0.0.1'

    server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    server.bind((host, port))
    server.listen(1)

    print('Server listening...')

    conn, addr = server.accept()
    print(f'Connected by {addr}')
    agent = DQNAgent()
    agent.load()

    while True:
        data = conn.recv(1024)
        if not data:
            break

        message = data.decode('utf-8')
        obj = json.loads(message)
        if obj['Type'] == 0:
            action, action_idx = agent.get_action(obj['State'])
            response = json.dumps(_parse_action(action))
        else:
            state = obj['State']
            next_state = obj['NextState']
            action = obj['Action']
            reward = obj['Reward']
            done = obj['Done']

            agent.remember(state, action, reward, next_state, done)
            
            if done == 1:
                agent.episode_count += 1
                
                print(f'Training Episode #{agent.episode_count}...')
                loss = agent.train()
                print(f'Episode #{agent.episode_count}, Epsilon: {agent.epsilon}, Loss:', loss)

                if agent.episode_count % agent.target_update == 0:
                    agent.update_target_network()
                    print('Target network updated!')
                
                agent.decay_epsilon()

                if agent.episode_count % 10 == 0:
                    agent.save()
            
            response = 'Okay!'

        conn.sendall(response.encode('utf-8'))

    conn.close()
    agent.save()


def main():
    HOST = '127.0.0.1'
    server_1 = Process(target=run_server, args=(HOST, 5000))
    server_2 = Process(target=run_server, args=(HOST, 5001))

    print('Starting Servers...')

    server_1.start()
    server_2.start()


    server_1.join()
    server_2.join()

    print('Both Servers are Closed!')

if __name__ == '__main__':
    main()