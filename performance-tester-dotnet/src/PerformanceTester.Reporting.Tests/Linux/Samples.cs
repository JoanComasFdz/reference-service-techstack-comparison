namespace PerformanceTester.Reporting.Tests.Linux;

/// <summary>
/// What Linux machines report, copied from real ones (shortened: the fields the detector doesn't read are left out
/// after the first processor).
/// </summary>
internal static class Samples
{
    /// <summary><c>/proc/cpuinfo</c> under WSL2 on a laptop: two of its sixteen logical processors.</summary>
    public const string CpuinfoWsl2 =
        """
        processor	: 0
        vendor_id	: GenuineIntel
        cpu family	: 6
        model		: 197
        model name	: Intel(R) Core(TM) Ultra 7 255H
        stepping	: 2
        microcode	: 0xffffffff
        cpu MHz		: 3686.400
        cache size	: 24576 KB
        physical id	: 0
        siblings	: 16
        core id		: 0
        cpu cores	: 8
        flags		: fpu vme de pse tsc msr pae mce cx8 apic sep mtrr pge mca cmov
        bogomips	: 7372.80

        processor	: 1
        vendor_id	: GenuineIntel
        model name	: Intel(R) Core(TM) Ultra 7 255H
        cpu MHz		: 3686.400
        physical id	: 0
        core id		: 0

        """;

    /// <summary><c>/proc/cpuinfo</c> on a two-socket server, whose processors run at different speeds.</summary>
    public const string CpuinfoTwoSockets =
        """
        processor	: 0
        model name	: Intel(R) Xeon(R) Gold 6248 CPU @ 2.50GHz
        cpu MHz		: 1000.112
        physical id	: 0
        core id		: 0

        processor	: 1
        model name	: Intel(R) Xeon(R) Gold 6248 CPU @ 2.50GHz
        cpu MHz		: 2501.000
        physical id	: 1
        core id		: 0

        """;

    /// <summary><c>/proc/cpuinfo</c> on a Raspberry Pi (ARM): no model name, no speed, no physical id.</summary>
    public const string CpuinfoArm =
        """
        processor	: 0
        BogoMIPS	: 108.00
        Features	: fp asimd evtstrm crc32 cpuid
        CPU implementer	: 0x41
        CPU architecture: 8
        CPU part	: 0xd08

        processor	: 1
        BogoMIPS	: 108.00

        """;

    /// <summary><c>/proc/meminfo</c>'s first lines.</summary>
    public const string Meminfo =
        """
        MemTotal:       16054000 kB
        MemFree:        12000000 kB
        MemAvailable:   14000000 kB
        Buffers:          123456 kB
        """;

    /// <summary><c>/etc/os-release</c> on Ubuntu.</summary>
    public const string OsReleaseUbuntu =
        """
        PRETTY_NAME="Ubuntu 24.04.5 LTS"
        NAME="Ubuntu"
        VERSION_ID="24.04"
        VERSION="24.04.5 LTS (Noble Numbat)"
        VERSION_CODENAME=noble
        ID=ubuntu
        ID_LIKE=debian
        HOME_URL="https://www.ubuntu.com/"
        """;

    /// <summary><c>/proc/version</c> under WSL2.</summary>
    public const string VersionWsl2 =
        "Linux version 6.6.87.2-microsoft-standard-WSL2 (root@439a258ad544) (gcc (GCC) 11.2.0, GNU ld (GNU Binutils) 2.37) #1 SMP PREEMPT_DYNAMIC Thu Jun  5 18:30:46 UTC 2025";

    /// <summary><c>/proc/version</c> under WSL1, whose kernel is Windows' own.</summary>
    public const string VersionWsl1 =
        "Linux version 4.4.0-19041-Microsoft (Microsoft@Microsoft.com) (gcc version 5.4.0 (GCC) ) #3996-Microsoft Thu Jan 01 00:00:00 PST 2024";

    /// <summary><c>/proc/version</c> on Ubuntu.</summary>
    public const string VersionUbuntu =
        "Linux version 6.8.0-49-generic (buildd@lcy02-amd64-103) (x86_64-linux-gnu-gcc-13 (Ubuntu 13.2.0-23ubuntu4) 13.2.0) #49-Ubuntu SMP PREEMPT_DYNAMIC Mon Nov  4 02:06:24 UTC 2024";

    /// <summary><c>lsblk -dno NAME,SIZE,TYPE --bytes</c> on a desktop: a loop device, a DVD drive and five disks.</summary>
    public const string LsblkDesktop =
        """
        loop0            4096 loop
        sda     4000787030016 disk
        sr0        1073741312 rom
        nvme0n1 2000398934016 disk
        nvme1n1  512110190592 disk
        hdb      640135028736 disk
        mmcblk0 1000204886016 disk

        """;

    /// <summary><c>lsblk -dno NAME,SIZE,TYPE --bytes</c> under WSL2: the virtual machine's disks.</summary>
    public const string LsblkWsl2 =
        """
        sda    406835200 disk
        sdb   2147483648 disk
        sdc 1099511627776 disk
        sdd 1099511627776 disk

        """;
}
