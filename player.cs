using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace gelly;

public class Player
{
    public Vector2 Position = new Vector2(100, 100);
    public Vector2 Velocity = Vector2.Zero;
    public int Width = 34;
    public int Height = 34;
    public bool IsGrounded = false;
    public float Stretch = 0f;

    private float _moveSpeed = 300f;
    private float _gravity = 1200f;
    private float _jumpForce = -550f;

    private bool _isDragging = false;
    private Vector2 _grabOffset = Vector2.Zero;
    private Vector2 _previousMousePos = Vector2.Zero;
    private Vector2 _throwVelocity = Vector2.Zero;
    private float _throwMultiplier = 1.4f;
    private float _maxThrowSpeed = 2000f;

    public Rectangle Hitbox
    {
        get { return new Rectangle((int)Position.X, (int)Position.Y, Width, Height); }
    }

    public void UpdateMouseGrab(MouseState mouse, Vector2 currentMousePos, float deltaTime)
    {
        if (mouse.LeftButton == ButtonState.Pressed)
        {
            if (!_isDragging && Hitbox.Contains(mouse.Position))
            {
                _isDragging = true;
                _grabOffset = Position - currentMousePos;
                Velocity = Vector2.Zero;
                _throwVelocity = Vector2.Zero;
                IsGrounded = false;
            }
            else if (_isDragging)
            {
                Position = currentMousePos + _grabOffset;
                Vector2 instantVelocity = (currentMousePos - _previousMousePos) / deltaTime;
                _throwVelocity = Vector2.Lerp(_throwVelocity, instantVelocity, 0.6f);
            }
        }
        else if (_isDragging)
        {
            _isDragging = false;
            Vector2 finalThrow = _throwVelocity * _throwMultiplier;
            if (Math.Abs(finalThrow.Y) > 400f) finalThrow.Y *= 1.3f;
            if (finalThrow.Length() > _maxThrowSpeed) { finalThrow.Normalize(); finalThrow *= _maxThrowSpeed; }
            Velocity = finalThrow;
            Stretch = 10f;
        }
        _previousMousePos = currentMousePos;
    }

    public bool IsBeingDragged() => _isDragging;

    public void ApplyMovementInput(KeyboardState keyboard, float deltaTime)
    {
        if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) Velocity.X = -_moveSpeed;
        else if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) Velocity.X = _moveSpeed;
        else Velocity.X = MathHelper.Lerp(Velocity.X, 0f, 10f * deltaTime);

        bool jumpPressed = keyboard.IsKeyDown(Keys.Space) || keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up);
        if (jumpPressed && IsGrounded)
        {
            Velocity.Y = _jumpForce;
            IsGrounded = false;
            Stretch = 8f;
        }
        Velocity.Y += _gravity * deltaTime;
    }

    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture)
    {
        int stretchY = (int)Stretch;
        int stretchX = (int)(Stretch * 0.6f);
        int drawWidth = Width - stretchX;
        int drawHeight = Height + stretchY;
        int drawX = (int)Position.X + (stretchX / 2);
        int drawY = (int)(Position.Y + Height) - drawHeight;

        Rectangle drawRect = new Rectangle(drawX, drawY, drawWidth, drawHeight);
        spriteBatch.Draw(pixelTexture, drawRect, _isDragging ? Color.Yellow : Color.LimeGreen);
    }
}