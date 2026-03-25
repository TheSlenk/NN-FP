import pygame, time
from enum import Enum

class Color(Enum):
    WHITE = (255, 255, 255)
    BLACK = (0, 0, 0)
    RED = (255, 0, 0)
    BLUE = (0, 0, 255)


class Game:
    def __init__(self, width: int = 800, height: int = 400):
        self.width = width
        self.height = height

        self.cars = [Car(-width // 4, 0, Color.RED), Car(width // 4, 0, Color.BLUE)]
        self.display = Display(width, height)
        self.clock = pygame.time.Clock()
    
    def play(self):
        running = True

        while running:
            for event in pygame.event.get():
                if event.type == pygame.QUIT:
                    running = False
            
            self.display.render(self)

            self.clock.tick(60)




class Display:
    def __init__(self, width, height):
        pygame.init()
        self.screen = pygame.display.set_mode((width, height))
        self.width = width
        self.height = height
    
    def _pos_to_screen(self, x: int, y: int):
        return (self.width // 2) + x, (self.height // 2) + y
    
    def render(self, game: Game):
        self.screen.fill(Color.BLACK.value)
        for car in game.cars:
            x, y = self._pos_to_screen(car.x, car.y)
            pygame.draw.rect(self.screen, car.color.value, (x, y, car.scale[0], car.scale[1]))
        pygame.display.update()

class Car:
    def __init__(self, x: int, y: int, color: Color):
        self.x = x
        self.y = y
        self.scale = (50, 50)
        self.color = color
    

if __name__ == '__main__':
    game = Game()
    game.play()