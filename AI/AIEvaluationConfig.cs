public struct AIEvaluationConfig
{
    public int configID;

    public float scorePerHP;

    public float scorePerStatMod;

    public float scorePerAP;

    public float scorePerBAP;

    public float scorePerMP;

    public float multiplierForPotentialTurn;

    public AIEvaluationConfig(int configID, float scorePerHP, float scorePerStatMod, float scorePerAP, float scorePerBAP, float scorePerMP, float multiplierForPotentialTurn)
    {
        this.configID = configID;
        this.scorePerHP = scorePerHP;
        this.scorePerStatMod = scorePerStatMod;
        this.scorePerAP = scorePerAP;
        this.scorePerBAP = scorePerBAP;
        this.scorePerMP = scorePerMP;
        this.multiplierForPotentialTurn = multiplierForPotentialTurn;
    }
}