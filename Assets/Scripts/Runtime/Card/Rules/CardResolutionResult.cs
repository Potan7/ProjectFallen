namespace Runtime.Card
{
    public readonly struct CardResolutionResult
    {
        public bool Succeeded { get; }
        public CardResolutionOutput Output { get; }

        public CardResolutionResult(bool succeeded, CardResolutionOutput output)
        {
            Succeeded = succeeded;
            Output = output;
        }
    }
}
