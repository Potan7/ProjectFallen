namespace Runtime.Game.Card
{
    public readonly struct CardResolutionResult
    {
        public bool Succeeded { get; }
        public GameplayResolutionOutput Output { get; }

        public CardResolutionResult(bool succeeded, GameplayResolutionOutput output)
        {
            Succeeded = succeeded;
            Output = output;
        }
    }
}
