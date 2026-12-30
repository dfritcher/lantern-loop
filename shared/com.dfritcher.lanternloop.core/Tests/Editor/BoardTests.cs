using System;
using NUnit.Framework;

namespace LanternLoop.Core.Tests
{
    public class BoardTests
    {
        [Test]
        public void Moves_forward_and_pays_the_landing_reward()
        {
            Move move = Board.Resolve(from: 0, die: 4);

            Assert.That(move.To, Is.EqualTo(4));
            Assert.That(move.Reward, Is.EqualTo(20));
        }

        [Test]
        public void Passing_start_wraps_around_and_adds_the_bonus()
        {
            Move move = Board.Resolve(from: 18, die: 3);

            Assert.That(move.To, Is.EqualTo(1));
            Assert.That(move.Reward, Is.EqualTo(10 + Board.StartBonus));
        }

        [Test]
        public void Landing_exactly_on_start_pays_the_bonus()
        {
            Move move = Board.Resolve(from: 19, die: 1);

            Assert.That(move.To, Is.EqualTo(0));
            Assert.That(move.Reward, Is.EqualTo(Board.StartBonus));
        }

        [Test]
        public void Reaching_the_last_space_does_not_pay_the_bonus()
        {
            Move move = Board.Resolve(from: 18, die: 1);

            Assert.That(move.To, Is.EqualTo(19));
            Assert.That(move.Reward, Is.EqualTo(40));
        }

        [TestCase(0)]
        [TestCase(7)]
        [TestCase(-1)]
        public void Rejects_an_impossible_die(int die)
        {
            Assert.That(() => Board.Resolve(0, die), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [TestCase(-1)]
        [TestCase(20)]
        public void Rejects_a_space_off_the_board(int from)
        {
            Assert.That(() => Board.Resolve(from, 1), Throws.TypeOf<ArgumentOutOfRangeException>());
        }
    }
}
