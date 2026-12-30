namespace ZenStates.Core.SMUCommands
{
    internal class SetPBOScalar : BaseSMUCommand
    {
        public SMU.Status? EnableStatus { get; private set; }

        public SetPBOScalar(SMU smu) : base(smu) { }

        public CmdResult Execute(uint arg = 1)
        {
            if (CanExecute() && (smu.Rsmu.SMU_MSG_SetPBOScalar != 0 || smu.Mp1Smu.SMU_MSG_SetPBOScalar != 0))
            {
                if (smu.Mp1Smu.SMU_MSG_SetPBO_EN > 0) // Allow PBO overdrive on Zen 2 / Zen 3
                    EnableStatus = smu.SendMp1Command(smu.Mp1Smu.SMU_MSG_SetPBO_EN, ref result.args);

                var limit = arg * 100;

                result.args = Utils.MakeCmdArgs(limit);

                var status = smu.SendRsmuCommand(smu.Rsmu.SMU_MSG_SetPBOScalar, ref result.args);
                if (status != SMU.Status.OK && smu.Mp1Smu.SMU_MSG_SetPBOScalar != 0)
                {
                    result.args = Utils.MakeCmdArgs(limit);
                    var fallback = smu.SendMp1Command(smu.Mp1Smu.SMU_MSG_SetPBOScalar, ref result.args);
                    if (fallback != SMU.Status.UNKNOWN_CMD) status = fallback;
                }

                result.status = status;
            }

            return base.Execute();
        }
    }
}
